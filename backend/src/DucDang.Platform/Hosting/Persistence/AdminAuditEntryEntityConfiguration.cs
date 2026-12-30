using DucDang.Platform.Primitives.Application.Admin;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DucDang.Platform.Hosting.Persistence;

/// <summary>
/// Shared EF Core mapping for append-only 365-day pseudonymous <see cref="AdminAuditEntry"/> records
/// (<c>admin_audit_entries</c>). Scoped under <c>ADR-050-02</c> (<c>Constitution B2</c>).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class AdminAuditEntryEntityConfiguration : IEntityTypeConfiguration<AdminAuditEntry>
{
    /// <summary>Configure.</summary>
    /// <param name="builder">builder.</param>
    public void Configure(EntityTypeBuilder<AdminAuditEntry> builder)
    {
        builder.ToTable("admin_audit_entries");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.ServiceName).HasMaxLength(64).IsRequired();
        builder.Property(e => e.ActorAdminId).IsRequired();
        builder.Property(e => e.Action).HasMaxLength(100).IsRequired();
        builder.Property(e => e.TargetType).HasMaxLength(64).IsRequired();
        builder.Property(e => e.TargetId).HasMaxLength(128).IsRequired();
        builder.Property(e => e.Reason).HasMaxLength(500).IsRequired();
        builder.Property(e => e.RedactedDiffSummary).HasMaxLength(4000);
        builder.Property(e => e.Outcome).HasMaxLength(32).IsRequired();
        builder.Property(e => e.CorrelationId).HasMaxLength(128).IsRequired();
        builder.Property(e => e.OccurredAtUtc).IsRequired();
        builder.Property(e => e.MetadataJson).HasMaxLength(4000);

        builder.HasIndex(e => new { e.OccurredAtUtc, e.Action })
            .IsDescending(true, false)
            .HasDatabaseName("IX_admin_audit_entries_OccurredAtUtc_Action");

        builder.HasIndex(e => new { e.TargetId, e.OccurredAtUtc })
            .IsDescending(false, true)
            .HasDatabaseName("IX_admin_audit_entries_TargetId_OccurredAtUtc");

        builder.HasIndex(e => e.ActorAdminId)
            .HasDatabaseName("IX_admin_audit_entries_ActorAdminId");

        builder.HasIndex(e => e.CorrelationId)
            .HasDatabaseName("IX_admin_audit_entries_CorrelationId");
    }
}

/// <summary>
/// Shared EF Core mapping for persisted runtime non-secret configuration overrides
/// (<c>service_config_overrides</c>).
/// </summary>
public sealed class ServiceConfigOverrideEntityConfiguration : IEntityTypeConfiguration<ServiceConfigOverride>
{
    /// <summary>Configure.</summary>
    /// <param name="builder">builder.</param>
    public void Configure(EntityTypeBuilder<ServiceConfigOverride> builder)
    {
        builder.ToTable("service_config_overrides");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.SectionKey).HasMaxLength(100).IsRequired();
        builder.Property(e => e.FieldKey).HasMaxLength(150).IsRequired();
        builder.Property(e => e.SerializedValue).HasMaxLength(4000).IsRequired();
        builder.Property(e => e.UpdatedAtUtc).IsRequired();
        builder.Property(e => e.UpdatedByAdminId).IsRequired();

        builder.HasIndex(e => new { e.SectionKey, e.FieldKey })
            .IsUnique()
            .HasDatabaseName("IX_service_config_overrides_SectionKey_FieldKey");
    }
}

/// <summary>
/// Shared EF Core mapping for monotonic section-level optimistic concurrency state
/// (<c>service_config_section_states</c>). Rows are never deleted on reset.
/// </summary>
public sealed class ServiceConfigSectionStateEntityConfiguration : IEntityTypeConfiguration<ServiceConfigSectionState>
{
    /// <summary>Configure.</summary>
    /// <param name="builder">builder.</param>
    public void Configure(EntityTypeBuilder<ServiceConfigSectionState> builder)
    {
        builder.ToTable("service_config_section_states");
        builder.HasKey(e => e.SectionKey);

        builder.Property(e => e.SectionKey).HasMaxLength(100).IsRequired();
        builder.Property(e => e.Version).IsRequired().IsConcurrencyToken();
        builder.Property(e => e.UpdatedAtUtc).IsRequired();
        builder.Property(e => e.UpdatedByAdminId).IsRequired();
    }
}
