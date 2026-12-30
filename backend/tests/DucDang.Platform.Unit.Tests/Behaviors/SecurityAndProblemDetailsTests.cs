using System.Security.Claims;
using DucDang.Platform.Hosting.Common;
using DucDang.Platform.Hosting.Security;
using DucDang.Platform.Primitives.Common;
using DucDang.Platform.Primitives.Common.Security;
using Microsoft.AspNetCore.Http;

namespace DucDang.Platform.Unit.Tests.Coverage;

public sealed class SecurityAndProblemDetailsTests
{
    [Fact]
    public void CanonicalUserIdentifierMasker_CoversAllBranches()
    {
        var id = Guid.Parse("12345678-1234-1234-1234-12345678abcd");
        CanonicalUserIdentifierMasker.FallbackForUser(id).Should().Be("usr_***abcd");
        CanonicalUserIdentifierMasker.MaskEmailOrNull(null).Should().BeNull();
        CanonicalUserIdentifierMasker.MaskEmailOrNull("   ").Should().BeNull();
        CanonicalUserIdentifierMasker.MaskEmailOrNull("bad").Should().Be(CanonicalUserIdentifierMasker.MalformedMask);
        CanonicalUserIdentifierMasker.MaskEmailOrNull("a@b@c.com").Should().Be(CanonicalUserIdentifierMasker.MalformedMask);
        CanonicalUserIdentifierMasker.MaskEmailOrNull("user@domain").Should().Be(CanonicalUserIdentifierMasker.MalformedMask);
        CanonicalUserIdentifierMasker.MaskEmailOrNull("alice@example.com").Should().Be("a***@e***.com");
        CanonicalUserIdentifierMasker.MaskEmail(null, id).Should().Be("usr_***abcd");
        CanonicalUserIdentifierMasker.MaskEmail("alice@example.com", id).Should().Be("a***@e***.com");
    }

    [Fact]
    public void FirebaseIdentityResolver_ResolvesGuidUidAndClaims()
    {
        var direct = Guid.NewGuid();
        FirebaseIdentityResolver.ResolveUserId(direct.ToString()).Should().Be(direct);
        var derived1 = FirebaseIdentityResolver.ResolveUserId("fb-uid-123");
        var derived2 = FirebaseIdentityResolver.ResolveUserId("fb-uid-123");
        derived1.Should().Be(derived2);

        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim("user_id", "fb-uid-123"),
                new Claim("email", "bob@example.com"),
                new Claim("email_verified", "true"),
                new Claim("firebase", "{\"sign_in_provider\":\"password\"}")
            ],
            "Firebase"));
        var claims = FirebaseIdentityResolver.ExtractClaims(principal);
        claims.UserId.Should().Be(derived1);
        claims.EmailVerified.Should().BeTrue();
        claims.IsAnonymous.Should().BeFalse();

        var anonPrincipal = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim("sub", "anon-1"),
                new Claim("firebase", "{\"sign_in_provider\":\"anonymous\"}")
            ],
            "Firebase"));
        var anonClaims = FirebaseIdentityResolver.ExtractClaims(anonPrincipal);
        anonClaims.IsAnonymous.Should().BeTrue();
        anonClaims.EmailVerified.Should().BeFalse();

        var missing = new ClaimsPrincipal(new ClaimsIdentity());
        var act = () => FirebaseIdentityResolver.ExtractClaims(missing);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void KernelRedactionCatalog_CoversSecretsCardsSsnAndHeaders()
    {
        KernelRedactionCatalog.IsSensitiveHeader("Authorization").Should().BeTrue();
        KernelRedactionCatalog.IsSensitiveHeader("Content-Type").Should().BeFalse();
        KernelRedactionCatalog.IsSensitiveQueryParam("token").Should().BeTrue();
        KernelRedactionCatalog.IsSensitiveQueryParam("page").Should().BeFalse();
        KernelRedactionCatalog.IsPreservedOperationalProperty("PromptTokens").Should().BeTrue();
        KernelRedactionCatalog.IsCredentialPropertyName("PromptTokens").Should().BeFalse();
        KernelRedactionCatalog.IsCredentialPropertyName("ApiKey").Should().BeTrue();
        KernelRedactionCatalog.IsCredentialPropertyName("DisplayName").Should().BeFalse();

        KernelRedactionCatalog.RedactSecrets(null).Should().BeEmpty();
        KernelRedactionCatalog.RedactSecrets("secret", maxChars: 0).Should().Be(KernelRedactionCatalog.TruncationMarker);
        var scrubbed = KernelRedactionCatalog.RedactSecrets("Bearer mytoken123 user@example.com password=hunter2", maxChars: 40);
        scrubbed.Should().Contain(KernelRedactionCatalog.TruncationMarker);

        KernelRedactionCatalog.ContainsLuhnCardNumber("4532015112830366").Should().BeTrue();
        KernelRedactionCatalog.ContainsLuhnCardNumber("4532015112830367").Should().BeFalse();
        KernelRedactionCatalog.ContainsApiKeyOrSecretShape(string.Concat("-----BEGIN ", "PRIVATE KEY-----")).Should().BeTrue();
        KernelRedactionCatalog.ContainsPasswordOrBearerJwt("password=abc").Should().BeTrue();
        KernelRedactionCatalog.ContainsSsn("123-45-6789").Should().BeTrue();
        KernelRedactionCatalog.ContainsSensitiveContent("plain harmless text").Should().BeFalse();
        KernelRedactionCatalog.ContainsSensitiveContent("123-45-6789").Should().BeTrue();
    }

    [Fact]
    public async Task ProblemDetailsExtensions_MapsAllStatusesAndWritesResponses()
    {
        ProblemDetailsExtensions.MapStatusCode(null).Should().Be(400);
        ProblemDetailsExtensions.MapStatusCode("svc.rate_limit_exceeded").Should().Be(429);
        ProblemDetailsExtensions.MapStatusCode("svc.forbidden").Should().Be(403);
        ProblemDetailsExtensions.MapStatusCode("svc.already_exists").Should().Be(409);
        ProblemDetailsExtensions.MapStatusCode("svc.not_found").Should().Be(404);
        ProblemDetailsExtensions.MapStatusCode("svc.other").Should().Be(400);

        var ctx = new DefaultHttpContext();
        ctx.Request.Path = "/api/test";
        ctx.Request.Headers["X-Correlation-Id"] = "corr-hdr";
        ctx.Response.Body = new MemoryStream();

        var fail = Result.Failure("item.not_found", new { id = 1 });
        var pd = fail.ToProblemDetails(ctx, detail: "missing", title: "Gone");
        pd.Status.Should().Be(404);
        pd.Extensions["correlationId"].Should().Be("corr-hdr");
        fail.ToProblemResult(ctx).Should().NotBeNull();

        var failT = Result<string>.Failure("item.conflict");
        failT.ToProblemDetails(ctx).Status.Should().Be(409);
        failT.ToProblemResult(ctx).Should().NotBeNull();

        await ctx.WriteResultError(fail, legacyCodeAlias: "OLD_404");
        ctx.Response.StatusCode.Should().Be(404);

        ctx.Response.Body = new MemoryStream();
        await ctx.WriteResultError(failT);
        ctx.Response.StatusCode.Should().Be(409);

        ctx.Response.Body = new MemoryStream();
        await ctx.WriteProblemDetailsAsync("custom.err", statusCode: 413, extensions: new Dictionary<string, object?> { ["extra"] = "v" });
        ctx.Response.StatusCode.Should().Be(413);

        var okAct = () => Result.Success().ToProblemDetails();
        okAct.Should().Throw<InvalidOperationException>();
        var okTAct = () => Result<int>.Success(1).ToProblemDetails();
        okTAct.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void CurrentIdentity_ResolvesClaimsAndCachesPerHttpContext()
    {
        var unauth = new CurrentIdentity((IHttpContextAccessor?)null);
        unauth.IsAuthenticated.Should().BeFalse();
        unauth.UserId.Should().BeNull();
        unauth.FirebaseUid.Should().BeNull();
        unauth.Email.Should().BeNull();
        unauth.EmailVerified.Should().BeFalse();
        unauth.IsAnonymous.Should().BeFalse();
        unauth.FindClaimValue(" ").Should().BeNull();

        var uid = Guid.NewGuid();
        var ctx = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim("user_id", uid.ToString()),
                    new Claim("firebase_uid", "fb-1"),
                    new Claim("email", "u@example.com"),
                    new Claim("email_verified", "true"),
                    new Claim("role", "admin")
                ],
                "Bearer"))
        };
        var accessor = new HttpContextAccessor { HttpContext = ctx };
        var id = new CurrentIdentity(accessor);
        id.IsAuthenticated.Should().BeTrue();
        id.UserId.Should().Be(uid);
        id.FirebaseUid.Should().Be("fb-1");
        id.Email.Should().Be("u@example.com");
        id.EmailVerified.Should().BeTrue();
        id.IsAnonymous.Should().BeFalse();
        id.FindClaimValue("role").Should().Be("admin");

        var fbPrincipal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("user_id", "fb-non-guid"), new Claim("is_anonymous", "false")],
            "Firebase"));
        var fbId = new CurrentIdentity(fbPrincipal);
        fbId.UserId.Should().NotBeNull();
        fbId.UserId.Should().Be(fbId.UserId); // cached branch
        fbId.FirebaseUid.Should().Be("fb-non-guid");
    }
}
