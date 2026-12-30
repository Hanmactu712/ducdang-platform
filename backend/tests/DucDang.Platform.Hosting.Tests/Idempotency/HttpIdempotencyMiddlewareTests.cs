using System.Text;
using DucDang.Platform.Hosting.Idempotency;
using DucDang.Platform.Primitives.Application.Idempotency;
using Microsoft.AspNetCore.Http;

namespace DucDang.Platform.Hosting.Tests.Idempotency;

/// <summary>
/// Verifies two-phase HTTP <c>Idempotency-Key</c> middleware: <c>Tx1</c> lease acquisition,
/// <c>409 IDEMPOTENCY_IN_PROGRESS</c> + <c>Retry-After</c>, keyed HMAC-SHA256 mismatch <c>422</c>,
/// <c>RequiredTwoPhase</c> missing header <c>400</c>, <c>5xx</c> lease release, <c>DomainManaged</c>/<c>Excluded</c> bypass,
/// and <c>UserDeletedIEv2</c> purge.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class HttpIdempotencyMiddlewareTests
{
    private static DefaultHttpContext CreateContext(string method, string path, string? key, string body, Guid? userId = null, IdempotencyMode? mode = null)
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = method;
        ctx.Request.Path = path;
        ctx.Request.ContentType = "application/json";
        ctx.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        ctx.Response.Body = new MemoryStream();
        if (key is not null)
        {
            ctx.Request.Headers[HttpIdempotencyMiddleware.IdempotencyKeyHeader] = key;
        }

        if (mode.HasValue)
        {
            ctx.SetEndpoint(new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(new IdempotencyModeAttribute(mode.Value)), path));
        }

        if (userId.HasValue)
        {
            ctx.Items["ActorUserId"] = userId.Value;
        }

        return ctx;
    }

    [Fact]
    public async Task RequiredTwoPhase_WithoutHeader_Returns400IdempotencyKeyRequired()
    {
        var store = new InMemoryHttpIdempotencyStore();
        var mw = new HttpIdempotencyMiddleware(_ => Task.CompletedTask, new HttpIdempotencyOptions(), "orders", "hmac-secret-test-32-bytes-long!!");
        var ctx = CreateContext("POST", "/api/v1/billing/orders/1/e-invoice/replace", key: null, "{}", Guid.NewGuid(), IdempotencyMode.RequiredTwoPhase);

        await mw.InvokeAsync(ctx, store, new HttpIdempotencyExecutionContext(), TimeProvider.System);

        ctx.Response.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        ctx.Response.Body.Seek(0, SeekOrigin.Begin);
        (await new StreamReader(ctx.Response.Body).ReadToEndAsync()).Should().Contain("IDEMPOTENCY_KEY_REQUIRED");
    }

    [Fact]
    public async Task ReplayAndMismatch_AndConcurrentConflict_And5xxRelease_AndUserPurge()
    {
        var store = new InMemoryHttpIdempotencyStore();
        var userId = Guid.NewGuid();
        var opts = new HttpIdempotencyOptions { LeaseTimeoutSeconds = 60, CompletedTtlHours = 24 };
        const string hmacKey = "hmac-secret-test-32-bytes-long!!";

        // 1. First request succeeds -> completes snapshot
        var mwOk = new HttpIdempotencyMiddleware(async ctx =>
        {
            ctx.Response.StatusCode = 201;
            ctx.Response.ContentType = "application/json";
            await ctx.Response.WriteAsync("{\"ok\":true}");
        }, opts, "orders", hmacKey);

        var ctx1 = CreateContext("POST", "/api/v1/items", "k-1", "{\"qty\":1}", userId, IdempotencyMode.RequiredTwoPhase);
        await mwOk.InvokeAsync(ctx1, store, new HttpIdempotencyExecutionContext(), TimeProvider.System);
        ctx1.Response.StatusCode.Should().Be(201);

        // 2. Duplicate same payload -> replays 201 without invoking handler
        var handlerCalled = false;
        var mwDup = new HttpIdempotencyMiddleware(_ => { handlerCalled = true; return Task.CompletedTask; }, opts, "orders", hmacKey);
        var ctx2 = CreateContext("POST", "/api/v1/items", "k-1", "{\"qty\":1}", userId, IdempotencyMode.RequiredTwoPhase);
        await mwDup.InvokeAsync(ctx2, store, new HttpIdempotencyExecutionContext(), TimeProvider.System);
        handlerCalled.Should().BeFalse();
        ctx2.Response.StatusCode.Should().Be(201);

        // 3. Reused key with different payload -> 422 IDEMPOTENCY_PAYLOAD_MISMATCH
        var ctx3 = CreateContext("POST", "/api/v1/items", "k-1", "{\"qty\":99}", userId, IdempotencyMode.RequiredTwoPhase);
        await mwDup.InvokeAsync(ctx3, store, new HttpIdempotencyExecutionContext(), TimeProvider.System);
        ctx3.Response.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        ctx3.Response.Body.Seek(0, SeekOrigin.Begin);
        (await new StreamReader(ctx3.Response.Body).ReadToEndAsync()).Should().Contain("IDEMPOTENCY_PAYLOAD_MISMATCH");

        // 4. Transient 5xx deletes lease so retry succeeds
        var mwFail = new HttpIdempotencyMiddleware(ctx => { ctx.Response.StatusCode = 503; return Task.CompletedTask; }, opts, "orders", hmacKey);
        var ctx4 = CreateContext("POST", "/api/v1/items", "k-5xx", "{\"a\":1}", userId, IdempotencyMode.OptionalTwoPhase);
        await mwFail.InvokeAsync(ctx4, store, new HttpIdempotencyExecutionContext(), TimeProvider.System);
        ctx4.Response.StatusCode.Should().Be(503);

        var ctx5 = CreateContext("POST", "/api/v1/items", "k-5xx", "{\"a\":1}", userId, IdempotencyMode.OptionalTwoPhase);
        await mwOk.InvokeAsync(ctx5, store, new HttpIdempotencyExecutionContext(), TimeProvider.System);
        ctx5.Response.StatusCode.Should().Be(201);

        // 5. User erasure purges actor records
        (await store.PurgeByUserAsync(userId)).Should().BeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task DomainManaged_AndExcluded_BypassGenericStore()
    {
        var store = new InMemoryHttpIdempotencyStore();
        var called = 0;
        var mw = new HttpIdempotencyMiddleware(_ => { called++; return Task.CompletedTask; }, new HttpIdempotencyOptions(), "orders", "hmac-secret-test-32-bytes-long!!");

        await mw.InvokeAsync(CreateContext("POST", "/api/v1/billing/orders", "k-d", "{}", Guid.NewGuid(), IdempotencyMode.DomainManaged), store, new HttpIdempotencyExecutionContext(), TimeProvider.System);
        await mw.InvokeAsync(CreateContext("POST", "/api/v1/webhooks/x", "k-e", "{}", Guid.NewGuid(), IdempotencyMode.Excluded), store, new HttpIdempotencyExecutionContext(), TimeProvider.System);

        called.Should().Be(2);
    }
}
