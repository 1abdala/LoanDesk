using LoanDesk.Domain.LoanApplications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LoanDesk.Infrastructure.Persistence.Configurations;

internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("AuditEntries");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        // Foreign key column with no matching C# property (a "shadow property").
        builder.Property<Guid>("LoanApplicationId");

        builder.Property(e => e.UserId).HasMaxLength(450).IsRequired();
        builder.Property(e => e.Comment).HasMaxLength(2000);

        // Timeline of one application, and the dashboard's processing-time queries.
        builder.HasIndex("LoanApplicationId", nameof(AuditEntry.OccurredAtUtc));
    }
}
