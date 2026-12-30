using System.Text;
using DucDang.Platform.Messaging.DeadLetter;
using DucDang.Platform.Messaging.Middleware;
using DucDang.Platform.Messaging.Serialization;
using DucDang.Platform.Primitives.Application.Idempotency;
using DucDang.Platform.Primitives.Application.Messaging;
using DucDang.Platform.Primitives.Domain;

namespace DucDang.Platform.Messaging.Tests;

/// <summary>
/// Verifies canonical <c>&lt;= 256 KiB</c> UTF-8 JSON envelope serialization, pre-deserialization rejection,
/// escape-text <c>bytea</c> DLQ SQL contract, and <c>Tx2</c> Wolverine idempotency finalization.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class CanonicalEnvelopeAndMessagingTests
{
    private sealed record TestEvent(
        Guid EventId,
        DateTimeOffset OccurredOnUtc,
        string CorrelationId,
        string Payload) : IIntegrationEvent;

    [Fact]
    public void CanonicalEnvelope_Enforces256KiBCap_AndRoundTripsMetadata()
    {
        var evt = new TestEvent(Guid.NewGuid(), DateTimeOffset.UtcNow, "corr-1", "hello");
        var bytes = CanonicalEnvelopeSerializer.Serialize(evt, "order-svc", "pk-1", "00-trace");
        bytes.Length.Should().BeLessThanOrEqualTo(CanonicalEnvelopeSerializer.MaxEnvelopeBytes);

        var env = CanonicalEnvelopeSerializer.TryDeserialize(bytes, out var failureReason);
        env.Should().NotBeNull(failureReason);
        env!.Metadata.SourceService.Should().Be("order-svc");
        env.Metadata.PartitionKey.Should().Be("pk-1");

        // Oversized payload (> 262,144 bytes) rejected pre-deserialization
        var huge = Encoding.UTF8.GetBytes(new string('A', CanonicalEnvelopeSerializer.MaxEnvelopeBytes + 1));
        CanonicalEnvelopeSerializer.TryDeserialize(huge, out var oversizedReason).Should().BeNull();
        oversizedReason.Should().Contain("262144");
    }

    [Fact]
    public void PlatformDeadLetterPurger_UsesEncodingSafeEscapeTextMatching()
    {
        var sql = PlatformDeadLetterPurger.BuildDeleteSql("inference");
        sql.Should().Contain("lower(encode(body, 'escape'))");
        sql.Should().NotContain("convert_from(body, 'UTF8')");
    }

    [Fact]
    public async Task DeadLetterPurger_MatchesMixedCaseUid_AlongsideBinaryPoisonBytes()
    {
        var binaryPoisonAndMixedUid = new byte[] { 0xFF, 0xFE, 0x80 }
            .Concat(Encoding.UTF8.GetBytes("{\"firebaseUid\":\"k9Pq2Rt7WxYz\"}"))
            .ToArray();

        PlatformDeadLetterPurger.MatchesBinaryEscapeToken(binaryPoisonAndMixedUid, "k9pq2rt7wxyz").Should().BeTrue();
        PlatformDeadLetterPurger.MatchesBinaryEscapeToken(binaryPoisonAndMixedUid, "OTHER_UID").Should().BeFalse();

        // Also verify Tx2 middleware marks finalized inside transaction
        var store = new DucDang.Platform.Hosting.Idempotency.InMemoryHttpIdempotencyStore();
        var key = new HttpIdempotencyRecordKey("svc", "user-1", "POST /x", "idem-1");
        await store.TryAcquireLeaseAsync(new HttpIdempotencyRecord
        {
            ServiceName = key.ServiceName,
            ActorScope = key.ActorScope,
            RouteKey = key.RouteKey,
            IdempotencyKey = key.IdempotencyKey,
            RequestFingerprintHmac = "mac",
            FingerprintKeyVersion = "v1",
            Status = HttpIdempotencyStatus.InProgress,
            LeaseExpiresAtUtc = DateTimeOffset.UtcNow.AddSeconds(60),
            CreatedAtUtc = DateTimeOffset.UtcNow,
            ExpiresAtUtc = DateTimeOffset.UtcNow.AddHours(24)
        }, DateTimeOffset.UtcNow);

        var execCtx = new DucDang.Platform.Hosting.Idempotency.HttpIdempotencyExecutionContext();
        execCtx.SetActiveLease(key, DateTimeOffset.UtcNow.AddHours(24));
        await WolverineIdempotencyTransactionMiddleware.FinalizeAsync(execCtx, store, new { ok = true });
        execCtx.IsFinalizedInTransaction.Should().BeTrue();
    }
}
