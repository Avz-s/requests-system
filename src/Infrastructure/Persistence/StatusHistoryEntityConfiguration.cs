using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace RequestsSystem.Infrastructure.Persistence;

/// <summary>Table `request_status_history`: audit rows, read per request in time order.</summary>
internal sealed class StatusHistoryEntityConfiguration : IEntityTypeConfiguration<StatusHistoryEntity>
{
    public void Configure(EntityTypeBuilder<StatusHistoryEntity> builder)
    {
        builder.ToTable("request_status_history", table =>
        {
            table.HasCheckConstraint("ck_request_status_history_previous_status", "previous_status BETWEEN 1 AND 4");
            table.HasCheckConstraint("ck_request_status_history_new_status", "new_status BETWEEN 1 AND 4");
        });

        builder.HasKey(h => h.Id).HasName("pk_request_status_history");
        builder.Property(h => h.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(h => h.RequestId).HasColumnName("request_id");
        builder.Property(h => h.PreviousStatus).HasColumnName("previous_status").HasConversion<short>();
        builder.Property(h => h.NewStatus).HasColumnName("new_status").HasConversion<short>();
        builder.Property(h => h.ChangedAt).HasColumnName("changed_at");
        builder.Property(h => h.ChangedBy).HasColumnName("changed_by").HasMaxLength(RequestEntityConfiguration.AssignedToMaxLength);

        // Requests are never deleted by the API; Restrict keeps audit rows from vanishing silently.
        builder.HasOne<RequestEntity>()
            .WithMany()
            .HasForeignKey(h => h.RequestId)
            .HasConstraintName("fk_request_status_history_requests")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(h => new { h.RequestId, h.ChangedAt, h.Id }).HasDatabaseName("ix_request_status_history_request_id_changed_at_id");
    }
}
