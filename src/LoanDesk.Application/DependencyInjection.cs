using LoanDesk.Application.Eligibility;
using LoanDesk.Application.LoanApplications;
using LoanDesk.Application.Review;
using LoanDesk.Domain.LoanApplications;
using Microsoft.Extensions.DependencyInjection;

namespace LoanDesk.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Thresholds are checked when the app starts: a typo in appsettings stops the
        // app immediately instead of silently approving everything.
        services.AddOptions<EligibilityOptions>()
            .BindConfiguration(EligibilityOptions.SectionName)
            .ValidateDataAnnotations()
            .Validate(o => o.MinRequestedAmount <= o.MaxRequestedAmount, "MinRequestedAmount must not exceed MaxRequestedAmount.")
            .Validate(o => o.MinTenureMonths <= o.MaxTenureMonths, "MinTenureMonths must not exceed MaxTenureMonths.")
            .ValidateOnStart();

        services.AddScoped<IEligibilityPolicy, EligibilityRules>();
        services.AddScoped<ApplicantApplicationService>();
        services.AddScoped<StaffApplicationService>();

        return services;
    }
}
