using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace RequestsSystem.Infrastructure.Persistence;

/// <summary>
/// Table `requests`: columns, constraints and the starting indexes from docs/plan.md (T4).
/// Each index is a hypothesis; T13 keeps it only if EXPLAIN shows it is used.
/// </summary>
internal sealed class RequestEntityConfiguration : IEntityTypeConfiguration<RequestEntity>
{
    public const int TitleMaxLength = 200;
    public const int OrganizationNameMaxLength = 200;
    public const int AssignedToMaxLength = 100;

    /// <summary>Deterministic ICU root collation: natural order for Hebrew and English, case-adjacent (Q13a).</summary>
    public const string TitleCollation = "und-x-icu";

    public void Configure(EntityTypeBuilder<RequestEntity> builder)
    {
        builder.ToTable("requests", table =>
        {
            table.HasCheckConstraint("ck_requests_status", "status BETWEEN 1 AND 4");
            table.HasCheckConstraint("ck_requests_priority", "priority BETWEEN 1 AND 3");
            table.HasCheckConstraint("ck_requests_version", "version >= 1");
        });

        builder.HasKey(r => r.Id).HasName("pk_requests");
        builder.Property(r => r.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(r => r.Title).HasColumnName("title").HasMaxLength(TitleMaxLength).UseCollation(TitleCollation);
        builder.Property(r => r.OrganizationName).HasColumnName("organization_name").HasMaxLength(OrganizationNameMaxLength);
        builder.Property(r => r.Status).HasColumnName("status").HasConversion<short>();
        builder.Property(r => r.Priority).HasColumnName("priority").HasConversion<short>();
        builder.Property(r => r.AssignedTo).HasColumnName("assigned_to").HasMaxLength(AssignedToMaxLength);
        builder.Property(r => r.CreatedAt).HasColumnName("created_at");
        builder.Property(r => r.UpdatedAt).HasColumnName("updated_at");
        builder.Property(r => r.Version).HasColumnName("version").HasDefaultValue(1);

        // Sorting and date ranges; `id` makes the order total so pages are stable.
        builder.HasIndex(r => new { r.CreatedAt, r.Id }).HasDatabaseName("ix_requests_created_at_id");
        builder.HasIndex(r => new { r.UpdatedAt, r.Id }).HasDatabaseName("ix_requests_updated_at_id");
        builder.HasIndex(r => new { r.Priority, r.Id }).HasDatabaseName("ix_requests_priority_id");
        builder.HasIndex(r => new { r.Title, r.Id }).HasDatabaseName("ix_requests_title_id");

        // Equality filters, newest first.
        builder.HasIndex(r => new { r.Status, r.CreatedAt, r.Id }).HasDatabaseName("ix_requests_status_created_at_id");
        builder.HasIndex(r => new { r.AssignedTo, r.CreatedAt, r.Id }).HasDatabaseName("ix_requests_assigned_to_created_at_id");
        builder.HasIndex(r => new { r.OrganizationName, r.CreatedAt, r.Id }).HasDatabaseName("ix_requests_organization_name_created_at_id");

        // Substring search (ILIKE '%text%') needs trigram indexes.
        builder.HasIndex(r => r.Title).HasDatabaseName("ix_requests_title_trgm").HasMethod("gin").HasOperators("gin_trgm_ops");
        builder.HasIndex(r => r.OrganizationName).HasDatabaseName("ix_requests_organization_name_trgm").HasMethod("gin").HasOperators("gin_trgm_ops");
    }
}
