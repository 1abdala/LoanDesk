using System.Net.Http.Json;
using LoanDesk.Application.LoanApplications;
using LoanDesk.Domain.Common;
using Microsoft.AspNetCore.Mvc.Testing;

namespace LoanDesk.IntegrationTests.Infrastructure;

/// <summary>Builds applications through the real applicant API, as the UAT tester would.</summary>
public static class ApplicationScenarios
{
    public static object EligibleDraft(decimal amount = 150_000m, int tenure = 36, string company = "Kedai Maju Sdn Bhd") => new
    {
        companyName = company,
        ssmRegistrationNumber = "202001012345",
        dateOfIncorporation = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-3),
        industry = "Retail",
        annualRevenue = 850_000m,
        requestedAmount = amount,
        purpose = "Purchase of delivery van",
        tenureMonths = tenure,
    };

    public static async Task<Guid> CreateDraftAsync(HttpClient applicant, object draft)
    {
        var response = await applicant.PostAsJsonAsync("/api/my/applications", draft);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<LoanApplicationResponse>(Json.Options))!.Id;
    }

    /// <summary>A new applicant creates, uploads a PDF and submits. Returns the application id.</summary>
    public static async Task<Guid> SubmittedApplicationAsync(this WebApplicationFactory<Program> factory, decimal amount = 150_000m)
    {
        var applicant = await factory.CreateClientAsAsync(UserRole.Applicant);
        var id = await CreateDraftAsync(applicant, EligibleDraft(amount));
        await DocumentApi.UploadPdfAsync(applicant, id);
        var submit = await applicant.PostAsJsonAsync($"/api/my/applications/{id}/submit", new { });
        submit.EnsureSuccessStatusCode();
        return id;
    }

    /// <summary>
    /// Submitted, reviewed and recommended by the given officer (a new one if none is given).
    /// Returns the application id, now in Pending Approval.
    /// </summary>
    public static async Task<Guid> PendingApprovalAsync(
        this WebApplicationFactory<Program> factory, HttpClient? officer = null, string recommendation = "Approve")
    {
        var id = await factory.SubmittedApplicationAsync();
        officer ??= await factory.CreateClientAsAsync(UserRole.LoanOfficer);
        (await officer.PostAsync($"/api/applications/{id}/start-review", null)).EnsureSuccessStatusCode();
        (await officer.PostAsJsonAsync($"/api/applications/{id}/recommend",
            new { recommendation, comment = "Healthy cash flow, 3 years of trading history." })).EnsureSuccessStatusCode();
        return id;
    }
}
