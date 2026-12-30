using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using DucDang.Platform.Primitives.Application.Idempotency;

namespace DucDang.Platform.Hosting.Idempotency;

/// <summary>
/// Shared EF Core Fluent configuration mapping <see cref="HttpIdempotencyRecord"/> onto
/// <c>http_idempotency_records</c> inside the owning service's isolated schema.
/// </summary>
/// <remarks>
/// Composite primary key <c>(service_name, actor_scope, route_key, idempotency_key)</c>;
/// indexed on <c>expires_at_utc</c> (TTL cleanup) and <c>actor_user_id</c> (GDPR erasure purge).
/// </remarks>
public sealed class HttpIdempotencyRecordEntityConfiguration : IEntityTypeConfiguration<HttpIdempotencyRecord>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<HttpIdempotencyRecord> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("http_idempotency_records");
        builder.HasKey(x => new { x.ServiceName, x.ActorScope, x.RouteKey, x.IdempotencyKey });

        builder.Property(x => x.ServiceName).HasColumnName("service_name").HasMaxLength(64).IsRequired();
        builder.Property(x => x.ActorScope).HasColumnName("actor_scope").HasMaxLength(128).IsRequired();
        builder.Property(x => x.RouteKey).HasColumnName("route_key").HasMaxLength(256).IsRequired();
        builder.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(128).IsRequired();
        builder.Property(x => x.RequestFingerprintHmac).HasColumnName("request_fingerprint_hmac").HasMaxLength(128).IsRequired();
        builder.Property(x => x.FingerprintKeyVersion).HasColumnName("fingerprint_key_version").HasMaxLength(32).IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<short>().IsRequired();
        builder.Property(x => x.LeaseExpiresAtUtc).HasColumnName("lease_expires_at_utc").IsRequired();
        builder.Property(x => x.ResponseStatusCode).HasColumnName("response_status_code");
        builder.Property(x => x.ResponseSyncHeadersJson).HasColumnName("response_sync_headers_json").HasColumnType("jsonb");
        builder.Property(x => x.ResponseBodyJson).HasColumnName("response_body_json").HasColumnType("jsonb");
        builder.Property(x => x.PreflightMarkerJson).HasColumnName("preflight_marker_json").HasColumnType("jsonb");
        builder.Property(x => x.ActorUserId).HasColumnName("actor_user_id");
        builder.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(x => x.ExpiresAtUtc).HasColumnName("expires_at_utc").IsRequired();

        builder.HasIndex(x => x.ExpiresAtUtc).HasDatabaseName("ix_http_idempotency_records_expires_at");
        builder.HasIndex(x => x.ActorUserId).HasDatabaseName("ix_http_idempotency_records_actor_user_id");
    }
}
