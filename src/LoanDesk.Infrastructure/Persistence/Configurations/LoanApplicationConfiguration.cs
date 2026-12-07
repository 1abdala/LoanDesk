using LoanDesk.Domain.LoanApplications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LoanDesk.Infrastructure.Persistence.Configurations;

internal sealed class LoanApplicationConfiguration : IEntityTypeConfiguration<LoanApplication>
{
    public void Configure(EntityTypeBuilder<LoanApplication> builder)
    {
        builder.ToTable("LoanApplications");

        builder.HasKey(a => a.Id);
        // The domain creates the Guid itself, so EF must not treat a set key as "already saved".
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.ApplicantId).HasMaxLength(450).IsRequired(); // 450 = Identity user id length
        builder.Property(a => a.RecommendedByUserId).HasMaxLength(450);

        builder.HasIndex(a => a.ApplicantId);    // "My applications"
        builder.HasIndex(a => a.Status);         // review queues and dashboard counts
        builder.HasIndex(a => a.SubmittedAtUtc); // queue order: oldest submission first

        // Optimistic concurrency: EF adds "WHERE Version = <value when loaded>" to every
        // UPDATE. If another user saved in between, 0 rows match and EF throws.
        builder.Property(a => a.Version).IsConcurrencyToken();

        // Value object stored as columns of the same table (no separate table, no join).
        builder.ComplexProperty(a => a.Details, details =>
        {
            details.Property(d => d.CompanyName).HasColumnName("CompanyName").HasMaxLength(200);
            details.Property(d => d.SsmRegistrationNumber).HasColumnName("SsmRegistrationNumber").HasMaxLength(20);
            details.Property(d => d.DateOfIncorporation).HasColumnName("DateOfIncorporation");
            details.Property(d => d.Industry).HasColumnName("Industry").HasMaxLength(100);
            details.Property(d => d.AnnualRevenue).HasColumnName("AnnualRevenue");
            details.Property(d => d.RequestedAmount).HasColumnName("RequestedAmount");
            details.Property(d => d.Purpose).HasColumnName("Purpose").HasMaxLength(1000);
            details.Property(d => d.TenureMonths).HasColumnName("TenureMonths");
        });

        // Child collections are loaded and saved through the private backing fields.
        // IsRequired: a document or audit entry can never exist without its application.
        builder.HasMany(a => a.Documents)
            .WithOne()
            .HasForeignKey("LoanApplicationId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(a => a.Documents).HasField("_documents");

        // Restrict: the database refuses to delete an application that has audit history (NFR-10).
        builder.HasMany(a => a.AuditEntries)
            .WithOne()
            .HasForeignKey("LoanApplicationId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(a => a.AuditEntries).HasField("_auditEntries");
    }
}
