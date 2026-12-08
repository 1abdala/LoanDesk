using System.Net;
using System.Net.Http.Json;
using LoanDesk.Application.Dashboard;
using LoanDesk.Domain.Common;
using LoanDesk.Domain.LoanApplications;
using LoanDesk.Infrastructure.DemoData;
using LoanDesk.Infrastructure.Identity;
using LoanDesk.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace LoanDesk.IntegrationTests.Dashboard;

/// <summary>US-13 / FR-70 - FR-72. UAT-34, UAT-35. Each test uses its own database.</summary>
public class DashboardTests
{
    private static async Task<DashboardResponse> GetDashboardAsync(LoanDeskApiFactory factory)
    {
        var officer = await factory.CreateClientAsAsync(UserRole.LoanOfficer);
        var response = await officer.GetAsync("/api/dashboard");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DashboardResponse>(Json.Options))!;
    }

    [Fact]
    public async Task Seeded_data_gives_the_documented_counts_and_averages()
    {
        using var factory = new LoanDeskApiFactory();
        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<DemoUserSeeder>().SeedAsync(TestUsers.Password);
            await scope.ServiceProvider.GetRequiredService<DemoApplicationSeeder>().SeedAsync();
        }

        var dashboard = await GetDashboardAsync(factory);

        Assert.Equal(
            [
                new StatusCount(ApplicationStatus.Submitted, 1),
                new StatusCount(ApplicationStatus.UnderReview, 1),
                new StatusCount(ApplicationStatus.InfoRequested, 1),
                new StatusCount(ApplicationStatus.PendingApproval, 2),
                new StatusCount(ApplicationStatus.Approved, 2),
                new StatusCount(ApplicationStatus.Rejected, 2),
            ],
            dashboard.CountsByStatus);
        Assert.Equal(9, dashboard.TotalExcludingDrafts); // the seeded draft is not counted (US-13 #1)
        Assert.Equal(4, dashboard.DecidedCount);
        Assert.Equal(6.0, dashboard.AverageTotalDays);            // (5 + 4 + 6 + 9) / 4
        Assert.Equal(4.5, dashboard.AverageBankProcessingDays);   // (2 + 4 + 6 + 6) / 4
    }

    [Fact]
    public async Task Without_decisions_the_averages_are_empty_not_zero()
    {
        // US-13 #3: the screen shows "-" for null.
        using var factory = new LoanDeskApiFactory();
        await factory.PendingApprovalAsync();

        var dashboard = await GetDashboardAsync(factory);

        Assert.Equal(0, dashboard.DecidedCount);
        Assert.Null(dashboard.AverageTotalDays);
        Assert.Null(dashboard.AverageBankProcessingDays);
        Assert.Equal(1, dashboard.CountsByStatus.Single(c => c.Status == ApplicationStatus.PendingApproval).Count);
        Assert.All(dashboard.CountsByStatus.Where(c => c.Status != ApplicationStatus.PendingApproval), c => Assert.Equal(0, c.Count));
    }

    [Fact]
    public async Task A_decision_through_the_api_is_counted()
    {
        using var factory = new LoanDeskApiFactory();
        var id = await factory.PendingApprovalAsync();
        var approver = await factory.CreateClientAsAsync(UserRole.Approver);
        (await approver.PostAsJsonAsync($"/api/applications/{id}/approve", new { reason = "Meets credit policy." })).EnsureSuccessStatusCode();

        var dashboard = await GetDashboardAsync(factory);

        Assert.Equal(1, dashboard.DecidedCount);
        Assert.NotNull(dashboard.AverageTotalDays);
        Assert.InRange(dashboard.AverageTotalDays!.Value, 0, 0.01); // decided seconds after submission
        Assert.Equal(dashboard.AverageTotalDays, dashboard.AverageBankProcessingDays); // no info request
    }

    [Theory]
    [InlineData(UserRole.LoanOfficer, HttpStatusCode.OK)]
    [InlineData(UserRole.Approver, HttpStatusCode.OK)]
    [InlineData(UserRole.Applicant, HttpStatusCode.Forbidden)]
    [InlineData(UserRole.Admin, HttpStatusCode.Forbidden)]
    public async Task Only_staff_can_open_the_dashboard(UserRole role, HttpStatusCode expected)
    {
        using var factory = new LoanDeskApiFactory();
        var client = await factory.CreateClientAsAsync(role);

        Assert.Equal(expected, (await client.GetAsync("/api/dashboard")).StatusCode);
    }
}
