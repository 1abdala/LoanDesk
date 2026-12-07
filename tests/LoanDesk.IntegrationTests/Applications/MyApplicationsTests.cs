using System.Net;
using System.Net.Http.Json;
using LoanDesk.Application.LoanApplications;
using LoanDesk.Domain.Common;
using LoanDesk.Domain.LoanApplications;
using LoanDesk.Infrastructure.Persistence;
using LoanDesk.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LoanDesk.IntegrationTests.Applications;

/// <summary>US-02, US-04, US-05, US-06 through the real API.</summary>
public class MyApplicationsTests(LoanDeskApiFactory factory) : IClassFixture<LoanDeskApiFactory>
{
    private const string BaseUrl = "/api/my/applications";

    /// <summary>A complete, eligible application (incorporated 3 years before today).</summary>
    private static object EligibleDraft(decimal amount = 150_000m, int tenure = 36) => new
    {
        companyName = "Kedai Maju Sdn Bhd",
        ssmRegistrationNumber = "202001012345",
        dateOfIncorporation = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-3),
        industry = "Retail",
        annualRevenue = 850_000m,
        requestedAmount = amount,
        purpose = "Purchase of delivery van",
        tenureMonths = tenure,
    };

    private static async Task<LoanApplicationResponse> CreateAsync(HttpClient client, object draft)
    {
        var response = await client.PostAsJsonAsync(BaseUrl, draft);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<LoanApplicationResponse>(Json.Options))!;
    }

    /// <summary>Document upload is part 2; until then documents are added directly through the domain.</summary>
    private async Task AddDocumentDirectlyAsync(Guid applicationId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LoanDeskDbContext>();
        var application = await db.LoanApplications.Include(a => a.Documents).SingleAsync(a => a.Id == applicationId);
        application.AddDocument("financial-statement.pdf", $"{Guid.NewGuid():N}.pdf", 1_000_000, DateTime.UtcNow);
        await db.SaveChangesAsync();
    }

    // ----- Create and read (US-02, US-05) -----

    [Fact]
    public async Task Create_empty_draft_returns_201_with_location_and_draft_status()
    {
        var client = await factory.CreateClientAsAsync(UserRole.Applicant);

        var response = await client.PostAsJsonAsync(BaseUrl, new { });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<LoanApplicationResponse>(Json.Options);
        Assert.Equal(ApplicationStatus.Draft, created!.Status);
        Assert.True(created.CanEdit);
        Assert.EndsWith($"{BaseUrl}/{created.Id}", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Status_is_sent_as_text_in_json()
    {
        var client = await factory.CreateClientAsAsync(UserRole.Applicant);
        var created = await CreateAsync(client, new { });

        var json = await client.GetStringAsync($"{BaseUrl}/{created.Id}");

        Assert.Contains("\"status\":\"Draft\"", json);
    }

    [Fact]
    public async Task Applicant_lists_only_their_own_applications()
    {
        var aminah = await factory.CreateClientAsAsync(UserRole.Applicant);
        var raj = await factory.CreateClientAsAsync(UserRole.Applicant);
        var first = await CreateAsync(aminah, EligibleDraft());
        var second = await CreateAsync(aminah, new { companyName = "Kedai Maju Sdn Bhd" });
        await CreateAsync(raj, new { companyName = "Teknik Sinar Sdn Bhd" });

        var list = await aminah.GetFromJsonAsync<List<LoanApplicationSummary>>(BaseUrl, Json.Options);

        Assert.Equal([first.Id, second.Id], list!.Select(a => a.Id).Order());
    }

    [Fact]
    public async Task Another_applicants_application_is_not_found()
    {
        // UAT-19 / A-15: 404, not 403, so the application's existence is not revealed.
        var aminah = await factory.CreateClientAsAsync(UserRole.Applicant);
        var raj = await factory.CreateClientAsAsync(UserRole.Applicant);
        var aminahsApplication = await CreateAsync(aminah, EligibleDraft());

        var get = await raj.GetAsync($"{BaseUrl}/{aminahsApplication.Id}");
        var put = await raj.PutAsJsonAsync($"{BaseUrl}/{aminahsApplication.Id}", new { companyName = "Hijacked" });
        var submit = await raj.PostAsJsonAsync($"{BaseUrl}/{aminahsApplication.Id}/submit", new { });

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, submit.StatusCode);
        var stillOriginal = await aminah.GetFromJsonAsync<LoanApplicationResponse>($"{BaseUrl}/{aminahsApplication.Id}", Json.Options);
        Assert.Equal("Kedai Maju Sdn Bhd", stillOriginal!.CompanyName);
    }

    [Theory]
    [InlineData(UserRole.LoanOfficer)]
    [InlineData(UserRole.Approver)]
    [InlineData(UserRole.Admin)]
    public async Task Staff_cannot_use_applicant_endpoints(UserRole role)
    {
        var client = await factory.CreateClientAsAsync(role);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(BaseUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(BaseUrl, new { })).StatusCode);
    }

    [Fact]
    public async Task Anonymous_caller_gets_401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(BaseUrl)).StatusCode);
    }

    // ----- Edit drafts (US-02) -----

    [Fact]
    public async Task Draft_changes_are_saved()
    {
        var client = await factory.CreateClientAsAsync(UserRole.Applicant);
        var created = await CreateAsync(client, EligibleDraft());

        var response = await client.PutAsJsonAsync($"{BaseUrl}/{created.Id}", EligibleDraft(amount: 180_000m));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var reloaded = await client.GetFromJsonAsync<LoanApplicationResponse>($"{BaseUrl}/{created.Id}", Json.Options);
        Assert.Equal(180_000m, reloaded!.RequestedAmount);
        Assert.Equal(ApplicationStatus.Draft, reloaded.Status);
    }

    public static TheoryData<string, object> InvalidFields() => new()
    {
        { "RequestedAmount", new { requestedAmount = -500 } },               // UAT-07
        { "RequestedAmount", new { requestedAmount = 150_000.123m } },
        { "SsmRegistrationNumber", new { ssmRegistrationNumber = "12AB" } },
        { "DateOfIncorporation", new { dateOfIncorporation = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(1) } },
        { "TenureMonths", new { tenureMonths = 0 } },
        { "AnnualRevenue", new { annualRevenue = -1 } },
    };

    [Theory]
    [MemberData(nameof(InvalidFields))]
    public async Task Invalid_field_value_is_rejected_with_the_field_name(string field, object draft)
    {
        var client = await factory.CreateClientAsAsync(UserRole.Applicant);

        var response = await client.PostAsJsonAsync(BaseUrl, draft);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains(field, problem!.Errors.Keys);
    }

    // ----- Submit (US-04) -----

    [Fact]
    public async Task Submit_reports_every_problem_at_once()
    {
        // UAT-15 plus a missing document: amount, tenure, company age and documents together.
        var client = await factory.CreateClientAsAsync(UserRole.Applicant);
        var created = await CreateAsync(client, new
        {
            companyName = "Kedai Maju Sdn Bhd", ssmRegistrationNumber = "202001012345",
            dateOfIncorporation = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-1),
            industry = "Retail", annualRevenue = 850_000m, requestedAmount = 5_000m,
            purpose = "Working capital", tenureMonths = 72,
        });

        var response = await client.PostAsJsonAsync($"{BaseUrl}/{created.Id}/submit", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(
            [
                "Requested amount must be between RM 20,000 and RM 1,000,000.",
                "Tenure must be between 6 and 60 months.",
                "Company must have been trading for at least 2 years.",
                "At least one supporting document is required.",
            ],
            problem!.Errors["Application"]);
    }

    [Fact]
    public async Task Submit_of_incomplete_draft_lists_the_missing_fields()
    {
        var client = await factory.CreateClientAsAsync(UserRole.Applicant);
        var created = await CreateAsync(client, new { companyName = "Kedai Maju Sdn Bhd" });

        var response = await client.PostAsJsonAsync($"{BaseUrl}/{created.Id}/submit", new { });

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("RequestedAmount is required.", problem!.Errors["Application"]);
        Assert.DoesNotContain("CompanyName is required.", problem.Errors["Application"]);
    }

    [Fact]
    public async Task Eligible_application_with_a_document_is_submitted_and_then_locked()
    {
        // UAT-16 / UAT-17: boundary values RM 1,000,000 and 6 months are accepted.
        var client = await factory.CreateClientAsAsync(UserRole.Applicant);
        var created = await CreateAsync(client, EligibleDraft(amount: 1_000_000m, tenure: 6));
        await AddDocumentDirectlyAsync(created.Id);

        var submit = await client.PostAsJsonAsync($"{BaseUrl}/{created.Id}/submit", new { });

        Assert.Equal(HttpStatusCode.OK, submit.StatusCode);
        var submitted = await submit.Content.ReadFromJsonAsync<LoanApplicationResponse>(Json.Options);
        Assert.Equal(ApplicationStatus.Submitted, submitted!.Status);
        Assert.False(submitted.CanEdit);

        // Locked: editing and submitting again are conflicts with the current status.
        var edit = await client.PutAsJsonAsync($"{BaseUrl}/{created.Id}", EligibleDraft());
        var again = await client.PostAsJsonAsync($"{BaseUrl}/{created.Id}/submit", new { });
        Assert.Equal(HttpStatusCode.Conflict, edit.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        var problem = await again.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Contains("not allowed", problem!.Title);
    }

    [Fact]
    public async Task Info_requested_application_can_be_updated_and_resubmitted()
    {
        // US-06. The officer steps are arranged through the domain until the officer API exists.
        var applicant = await factory.CreateUserAsync(UserRole.Applicant);
        var client = await factory.CreateClientAsAsync(applicant);
        var created = await CreateAsync(client, EligibleDraft());
        await AddDocumentDirectlyAsync(created.Id);
        await client.PostAsJsonAsync($"{BaseUrl}/{created.Id}/submit", new { });

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LoanDeskDbContext>();
            var application = await db.LoanApplications.Include(a => a.AuditEntries).SingleAsync(a => a.Id == created.Id);
            var officer = new Actor("officer-test", UserRole.LoanOfficer);
            application.StartReview(officer, DateTime.UtcNow);
            application.RequestInformation(officer, "Please upload 2025 audited accounts.", DateTime.UtcNow);
            await db.SaveChangesAsync();
        }

        var update = await client.PutAsJsonAsync($"{BaseUrl}/{created.Id}", EligibleDraft(amount: 120_000m));
        var resubmit = await client.PostAsJsonAsync($"{BaseUrl}/{created.Id}/submit", new { comment = "Accounts uploaded." });

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal(HttpStatusCode.OK, resubmit.StatusCode);
        var result = await resubmit.Content.ReadFromJsonAsync<LoanApplicationResponse>(Json.Options);
        Assert.Equal(ApplicationStatus.Submitted, result!.Status);
        Assert.Equal(120_000m, result.RequestedAmount);
    }

    [Fact]
    public async Task Unknown_application_id_returns_404()
    {
        var client = await factory.CreateClientAsAsync(UserRole.Applicant);

        var response = await client.GetAsync($"{BaseUrl}/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ----- Configuration (FR-53) -----

    [Fact]
    public async Task Eligibility_thresholds_are_read_from_configuration()
    {
        // US-04 #8: the bank raises the minimum amount without a code change.
        using var stricter = factory.WithWebHostBuilder(b => b.UseSetting("Eligibility:MinRequestedAmount", "200000"));
        var applicant = await stricter.CreateUserAsync(UserRole.Applicant);
        var client = await stricter.CreateClientAsAsync(applicant);
        var created = await CreateAsync(client, EligibleDraft(amount: 150_000m));

        var response = await client.PostAsJsonAsync($"{BaseUrl}/{created.Id}/submit", new { });

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("Requested amount must be between RM 200,000 and RM 1,000,000.", problem!.Errors["Application"]);
    }

    [Fact]
    public void Inconsistent_thresholds_stop_the_app_from_starting()
    {
        using var broken = factory.WithWebHostBuilder(b => b.UseSetting("Eligibility:MinTenureMonths", "100"));

        var error = Assert.Throws<OptionsValidationException>(() => broken.CreateClient());

        Assert.Contains("MinTenureMonths must not exceed MaxTenureMonths.", error.Message);
    }
}
