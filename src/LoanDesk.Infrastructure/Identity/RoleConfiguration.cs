using LoanDesk.Domain.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LoanDesk.Infrastructure.Identity;

/// <summary>
/// Inserts the four roles through the migration (HasData), so they exist in every
/// environment. Ids and concurrency stamps are fixed values: if they changed on every
/// build, EF would generate a new migration each time.
/// </summary>
internal sealed class RoleConfiguration : IEntityTypeConfiguration<IdentityRole>
{
    public void Configure(EntityTypeBuilder<IdentityRole> builder)
    {
        builder.HasData(
            Role(UserRole.Applicant, "6f0b4c1e-1c4a-4c55-9a51-0d7f6a1b0001"),
            Role(UserRole.LoanOfficer, "6f0b4c1e-1c4a-4c55-9a51-0d7f6a1b0002"),
            Role(UserRole.Approver, "6f0b4c1e-1c4a-4c55-9a51-0d7f6a1b0003"),
            Role(UserRole.Admin, "6f0b4c1e-1c4a-4c55-9a51-0d7f6a1b0004"));
    }

    private static IdentityRole Role(UserRole role, string id) => new()
    {
        Id = id,
        Name = role.ToString(),
        NormalizedName = role.ToString().ToUpperInvariant(),
        ConcurrencyStamp = id,
    };
}
