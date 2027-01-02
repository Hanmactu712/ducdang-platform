using DucDang.Platform.Messaging.Aws;
using DucDang.Platform.Messaging.Gcp;
using DucDang.Platform.Payments.Iap;
using DucDang.Platform.Secrets.Aws;
using DucDang.Platform.Secrets.Gcp;
using DucDang.Platform.Storage.Firebase;
using DucDang.Platform.Storage.S3;

namespace Sample.WriteHost.CloudAdapters;

/// <summary>
/// Opt-in, config-switched reference snippets demonstrating how to enable all six cloud adapter modules
/// of <c>DucDang.Platform</c> without requiring cloud credentials for local/Docker runs:
/// <list type="bullet">
///   <item><description><c>DucDang.Platform.Messaging.Aws</c> (SNS/SQS options &amp; queue naming)</description></item>
///   <item><description><c>DucDang.Platform.Messaging.Gcp</c> (Pub/Sub options &amp; Google Play RTDN bridge)</description></item>
///   <item><description><c>DucDang.Platform.Secrets.Aws</c> (AWS Secrets Manager)</description></item>
///   <item><description><c>DucDang.Platform.Secrets.Gcp</c> (GCP Secret Manager)</description></item>
///   <item><description><c>DucDang.Platform.Storage.S3</c> (Amazon S3 / compatible object storage)</description></item>
///   <item><description><c>DucDang.Platform.Storage.Firebase</c> (Firebase Cloud Storage)</description></item>
/// </list>
/// </summary>
public static class SampleCloudAdapterExtensions
{
    /// <summary>
    /// Binds opt-in cloud adapter options and registers cloud SDK integrations strictly when explicitly enabled
    /// via configuration (<c>Sample:CloudAdapters</c>).
    /// </summary>
    public static IServiceCollection AddSampleOptInCloudAdapters(
        this IServiceCollection services,
        IConfiguration configuration,
        string serviceName)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);

        // 1) AWS SNS/SQS messaging options (DucDang.Platform.Messaging.Aws)
        services.AddOptions<AwsSnsSqsOptions>()
            .Bind(configuration.GetSection(AwsSnsSqsOptions.SectionName));
        if (configuration.GetValue("Sample:CloudAdapters:EnableAwsMessaging", false))
        {
            // Example deterministic SQS queue name helper:
            // var ordersQueue = AwsSnsSqsTransportAdapter.BuildQueueName(serviceName, SampleTopologyCatalog.OrdersTopic);
        }

        // 2) GCP Pub/Sub messaging options & RTDN ingress bridge (DucDang.Platform.Messaging.Gcp)
        services.AddOptions<GcpPubSubOptions>()
            .Bind(configuration.GetSection(GcpPubSubOptions.SectionName));
        if (configuration.GetValue("Sample:CloudAdapters:EnableGcpMessaging", false))
        {
            // Wire raw Google Play RTDN payloads from Pub/Sub into Payments without coupling broker SDKs:
            // var subName = GcpPubSubTransportAdapter.BuildSubscriptionName(serviceName, "play.rtdn");
            services.AddSingleton(sp => new GcpPubSubGooglePlayRtdnIngressBridge((payload, attrs, ct) =>
            {
                var ingress = sp.GetService<IGooglePlayRtdnPayloadIngress>();
                return ingress is not null
                    ? ingress.HandleRawRtdnAsync(payload, attrs, ct)
                    : Task.CompletedTask;
            }));
        }

        // 3) Secrets vault provider switch (DucDang.Platform.Secrets.Aws / Secrets.Gcp)
        var secretsProvider = configuration["Secrets:Provider"] ?? "None";
        if (string.Equals(secretsProvider, "AwsSecretsManager", StringComparison.OrdinalIgnoreCase))
        {
            // Requires IAM role / IRSA default credential chain (zero static credentials in config).
            services.AddPlatformAwsSecretsManager();
        }
        else if (string.Equals(secretsProvider, "GcpSecretManager", StringComparison.OrdinalIgnoreCase))
        {
            var projectId = configuration["Secrets:GcpProjectId"]
                ?? throw new InvalidOperationException("Secrets:GcpProjectId is required when Secrets:Provider=GcpSecretManager.");
            services.AddPlatformGcpSecretManager(projectId);
        }

        // 4) File storage backend override (DucDang.Platform.Storage.S3 / Storage.Firebase)
        //    Default is LocalFileStorageBackend registered by profile.EnableFileStorage = true.
        var storageProvider = configuration["Storage:Provider"] ?? "Local";
        if (string.Equals(storageProvider, "S3", StringComparison.OrdinalIgnoreCase))
        {
            // Commented production snippet (requires AWS credentials / IRSA & Storage:BucketName):
            // var bucket = configuration["Storage:BucketName"]!;
            // services.AddPlatformS3Storage(bucket);
            _ = typeof(S3FileStorageBackend);
        }
        else if (string.Equals(storageProvider, "Firebase", StringComparison.OrdinalIgnoreCase))
        {
            // Commented production snippet (requires GCP ADC & Storage:BucketName):
            // var bucket = configuration["Storage:BucketName"]!;
            // services.AddPlatformFirebaseStorage(bucket);
            _ = typeof(FirebaseFileStorageBackend);
        }

        return services;
    }
}
