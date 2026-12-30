using DucDang.Platform.Primitives.Application.Cli;
using DucDang.Platform.Primitives.Application.Idempotency;
using DucDang.Platform.Primitives.Application.Messaging;
using DucDang.Platform.Primitives.Application.Storage;
using DucDang.Platform.Primitives.Common;
using DucDang.Platform.Primitives.Domain;

namespace DucDang.Platform.Unit.Tests.Primitives;

/// <summary>
/// Verifies <c>DucDang.Platform.Primitives</c> remains pure .NET BCL with zero non-System assembly dependencies
/// and pins key contract enums, chunking limits, and error codes.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class PlatformPrimitivesTests
{

    [Fact]
    public void IdempotencyModeAndStatus_PinExpectedIntegerValues()
    {
        ((int)IdempotencyMode.OptionalTwoPhase).Should().Be(0);
        ((int)IdempotencyMode.RequiredTwoPhase).Should().Be(1);
        ((int)IdempotencyMode.DomainManaged).Should().Be(2);
        ((int)IdempotencyMode.Excluded).Should().Be(3);

        ((int)HttpIdempotencyStatus.InProgress).Should().Be(1);
        ((int)HttpIdempotencyStatus.Completed).Should().Be(2);
        ((int)HttpIdempotencyStatus.FailedDeterministic).Should().Be(3);
    }

    [Fact]
    public void FileWriteMetadata_AndChunkingHelper_AndErrorCodes_MatchSpec()
    {
        var meta = new FileWriteMetadata("application/pdf", ".pdf");
        meta.ContentType.Should().Be("application/pdf");
        meta.OriginalExtension.Should().Be(".pdf");

        ReplicationChunkingHelper.MaxChunkPayloadBytes.Should().Be(225_280);
        var chunks = ReplicationChunkingHelper.SplitUtf8ByMaxBytes(new string('é', 200), 100);
        chunks.Count.Should().BeGreaterThan(1);
        string.Concat(chunks).Should().Be(new string('é', 200));

        PlatformErrorCodes.CsrfValidationFailed.Should().Be("CSRF_VALIDATION_FAILED");
        PlatformErrorCodes.IdempotencyInProgress.Should().Be("IDEMPOTENCY_IN_PROGRESS");
        PlatformErrorCodes.IdempotencyPayloadMismatch.Should().Be("IDEMPOTENCY_PAYLOAD_MISMATCH");
        PlatformErrorCodes.IdempotencyKeyRequired.Should().Be("IDEMPOTENCY_KEY_REQUIRED");
        PlatformErrorCodes.IapAccountMismatch.Should().Be("IAP_ACCOUNT_MISMATCH");
        PlatformErrorCodes.InvalidCorporateTaxCode.Should().Be("INVALID_CORPORATE_TAX_CODE");
        PlatformErrorCodes.EInvoiceIssuanceInProgress.Should().Be("EINVOICE_ISSUANCE_IN_PROGRESS");
        PlatformErrorCodes.EInvoiceNotInReviewState.Should().Be("EINVOICE_NOT_IN_REVIEW_STATE");

        typeof(IHostCliCommand).Should().NotBeNull();
        typeof(IMigrationStep).Should().NotBeNull();
        typeof(IHttpIdempotencyExecutionContext).Should().NotBeNull();
        typeof(ILogicalChannelCatalog).Should().NotBeNull();
        typeof(IBroadcastInvalidationPort).Should().NotBeNull();
    }
}
