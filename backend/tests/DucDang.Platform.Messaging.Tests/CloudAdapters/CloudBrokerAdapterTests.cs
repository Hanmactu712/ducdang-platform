using DucDang.Platform.Messaging.Aws;
using DucDang.Platform.Messaging.Gcp;

namespace DucDang.Platform.Messaging.Tests.CloudAdapters;

/// <summary>
/// Verifies cloud broker adapter options, <c>RawMessageDelivery = true</c> default on AWS SNS/SQS,
/// GCP Pub/Sub DLT configuration, and decoupled RTDN payload ingress bridge wiring.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class CloudBrokerAdapterTests
{
    [Fact]
    public void AwsSnsSqsOptions_EnforcesRawMessageDelivery_And7DayDlqRetention()
    {
        var opts = new AwsSnsSqsOptions { Region = "ap-southeast-1" };
        opts.RawMessageDelivery.Should().BeTrue();
        opts.UseFifo.Should().BeFalse();
        opts.DeadLetterRetentionDays.Should().BeLessThanOrEqualTo(7);
        AwsSnsSqsTransportAdapter.BuildQueueName("platform-read", "ledger.read-sync").Should().Be("platform-read-ledger-read-sync");
    }

    [Fact]
    public async Task GcpPubSubRtdnBridge_InvokesRawPayloadDelegate_WithoutPaymentsCoupling()
    {
        byte[]? received = null;
        var bridge = new GcpPubSubGooglePlayRtdnIngressBridge(async (payload, headers, _) =>
        {
            received = payload.ToArray();
            headers["messageId"].Should().Be("msg-1");
            await Task.CompletedTask;
        });

        await bridge.DispatchAsync("{\"test\":true}"u8.ToArray(), new Dictionary<string, string> { ["messageId"] = "msg-1" });
        received.Should().NotBeNull();
        System.Text.Encoding.UTF8.GetString(received!).Should().Be("{\"test\":true}");
    }
}
