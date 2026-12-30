namespace DucDang.Platform.Messaging.Aws;

/// <summary>
/// Configuration options for the AWS SNS/SQS transport adapter.
/// </summary>
/// <remarks>
/// Defaults to <see cref="RawMessageDelivery"/> = <see langword="true"/> so SNS→SQS avoids wrapper bloat
/// and preserves the full <c>256 KiB</c> canonical UTF-8 JSON envelope cap (including <c>220 KB</c> chunks).
/// </remarks>
public sealed class AwsSnsSqsOptions
{
    /// <summary>Configuration section name (<c>Messaging:AwsSnsSqs</c>).</summary>
    public const string SectionName = "Messaging:AwsSnsSqs";

    /// <summary>AWS region name (e.g. <c>ap-southeast-1</c>).</summary>
    public string Region { get; set; } = string.Empty;

    /// <summary>Enforces raw UTF-8 JSON delivery on SNS→SQS subscriptions (default <see langword="true"/>).</summary>
    public bool RawMessageDelivery { get; set; } = true;

    /// <summary>Uses FIFO SNS/SQS queues when explicitly enabled (Standard mode is default).</summary>
    public bool UseFifo { get; set; }

    /// <summary>SQS redrive DLQ safety-net retention in days (default and recommended max: 7).</summary>
    public int DeadLetterRetentionDays { get; set; } = 7;
}

/// <summary>
/// Naming and topology helpers for AWS SNS topics fanning out to per-service durable SQS queues.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class AwsSnsSqsTransportAdapter
{
    /// <summary>Builds the canonical durable SQS queue name for <paramref name="serviceName"/> and <paramref name="logicalTopic"/>.</summary>
    /// <param name="serviceName">Consuming service identifier.</param>
    /// <param name="logicalTopic">Logical topic name.</param>
    /// <param name="useFifo">When <see langword="true"/>, appends <c>.fifo</c>.</param>
    /// <returns>Sanitized SQS queue name.</returns>
    public static string BuildQueueName(string serviceName, string logicalTopic, bool useFifo = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);
        ArgumentException.ThrowIfNullOrWhiteSpace(logicalTopic);
        var baseName = $"{serviceName}-{logicalTopic.Replace('.', '-')}";
        return useFifo ? baseName + ".fifo" : baseName;
    }
}
