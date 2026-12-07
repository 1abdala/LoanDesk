using LoanDesk.Domain.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace LoanDesk.Infrastructure.Identity;

/// <summary>
/// Creates the fictional demo accounts listed in docs/uat-test-cases.md.
/// Runs only when a demo password is configured (user-secrets locally,
/// App Service configuration in the Azure demo). Safe to run repeatedly.
/// </summary>
public sealed class DemoUserSeeder(UserManager<IdentityUser> userManager, ILogger<DemoUserSeeder> logger)
{
    private static readonly (string Email, UserRole[] Roles)[] DemoUsers =
    [
        ("aminah@kedaimaju.demo", [UserRole.Applicant]),
        ("raj@tekniksinar.demo", [UserRole.Applicant]),
        ("officer1@loandesk.demo", [UserRole.LoanOfficer]),
        ("approver1@loandesk.demo", [UserRole.Approver]),
        ("officerapprover@loandesk.demo", [UserRole.LoanOfficer, UserRole.Approver]),
        ("admin@loandesk.demo", [UserRole.Admin]),
    ];

    public async Task SeedAsync(string? demoPassword)
    {
        if (string.IsNullOrWhiteSpace(demoPassword))
        {
            logger.LogWarning("DemoUsers:Password is not configured; demo users were not created.");
            return;
        }

        foreach (var (email, roles) in DemoUsers)
        {
            if (await userManager.FindByEmailAsync(email) is not null) continue;

            var user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
            var created = await userManager.CreateAsync(user, demoPassword);
            if (!created.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not create demo user {email}: {string.Join(" ", created.Errors.Select(e => e.Description))}");
            }

            await userManager.AddToRolesAsync(user, roles.Select(r => r.ToString()));
            logger.LogInformation("Created demo user {Email}", email);
        }
    }
}
