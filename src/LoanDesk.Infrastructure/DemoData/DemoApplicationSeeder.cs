using LoanDesk.Application.Common;
using LoanDesk.Application.Documents;
using LoanDesk.Domain.Common;
using LoanDesk.Domain.LoanApplications;
using LoanDesk.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LoanDesk.Infrastructure.DemoData;

/// <summary>
/// Creates fictional loan applications in every status for demos and UAT
/// (docs/uat-test-cases.md, section 2.1). Each application is built through the
/// domain methods with historic timestamps, so the state machine, eligibility rules
/// and four-eyes rule apply exactly as they do to real data, and every seeded
/// timeline is one the system could have produced.
///
/// Safe to run repeatedly: an application is skipped if its applicant already has
/// one with the same purpose. Needs the demo users (DemoUserSeeder) to exist.
/// </summary>
public sealed class DemoApplicationSeeder(
    LoanDeskDbContext db,
    UserManager<IdentityUser> userManager,
    IDocumentStorage storage,
    IEligibilityPolicy eligibility,
    TimeProvider timeProvider,
    ILogger<DemoApplicationSeeder> logger)
{
    private const string Aminah = "aminah@kedaimaju.demo";
    private const string Raj = "raj@tekniksinar.demo";
    private const string Officer1 = "officer1@loandesk.demo";
    private const string Approver1 = "approver1@loandesk.demo";
    private const string OfficerApprover = "officerapprover@loandesk.demo";

    /// <summary>One step of an application's history, at a time relative to its first submission.</summary>
    private sealed record Step(
        double HoursAfterStart,
        LoanAction Action,
        string ActorEmail,
        string? Comment = null,
        Recommendation? Recommendation = null,
        string? UploadFirst = null);

    private sealed record DemoApplication(
        string ApplicantEmail,
        int StartDaysAgo,
        LoanApplicationDetails Details,
        string[] Documents,
        Step[] Steps);

    /// <summary>Hours after day 0, 09:00 Malaysia time. D(1, 15) is the next day at 15:00 MYT.</summary>
    private static double D(int day, int hourMyt) => day * 24 + (hourMyt - 9);

    private static LoanApplicationDetails KedaiMaju(decimal amount, string purpose, int tenure) =>
        new("Kedai Maju Sdn Bhd", "201901008765", new DateOnly(2019, 3, 15), "Retail", 850_000m, amount, purpose, tenure);

    private static LoanApplicationDetails TeknikSinar(decimal amount, string purpose, int tenure) =>
        new("Teknik Sinar Sdn Bhd", "201501021234", new DateOnly(2015, 6, 1), "Manufacturing", 2_400_000m, amount, purpose, tenure);

    // The four decided applications give the UAT-35 dashboard values:
    // total time 5 + 4 + 6 + 9 = 24 days, bank processing time 2 + 4 + 6 + 6 = 18 days.
    private static readonly DemoApplication[] Applications =
    [
        // ----- Decided -----

        // Approved through exactly the 8-entry path of US-12, with the timings of the
        // worked example in process-flow.md: total 5 days, 3 days Info Requested, bank 2 days.
        new(Aminah, 40, KedaiMaju(120_000m, "Delivery van for the Shah Alam branch", 36),
            ["financial-statement.pdf"],
            [
                new(D(0, 9), LoanAction.Submit, Aminah),
                new(D(0, 14), LoanAction.StartReview, Officer1),
                new(D(1, 9), LoanAction.RequestInfo, Officer1, "Please upload your 2025 audited accounts."),
                new(D(4, 9), LoanAction.Resubmit, Aminah, "Audited accounts uploaded.", UploadFirst: "audited-accounts-2025.pdf"),
                new(D(4, 11), LoanAction.StartReview, Officer1),
                new(D(4, 16), LoanAction.Recommend, Officer1, "Healthy cash flow; van quotation verified.", Recommendation.Approve),
                new(D(5, 9), LoanAction.Approve, Approver1, "Meets credit policy; recommended by officer."),
            ]),

        // Approved without an information request: total 4 days, bank 4 days.
        new(Raj, 32, TeknikSinar(450_000m, "CNC milling machine", 60),
            ["financial-statement.pdf", "machine-quotation.pdf"],
            [
                new(D(0, 9), LoanAction.Submit, Raj),
                new(D(0, 14), LoanAction.StartReview, Officer1),
                new(D(3, 10), LoanAction.Recommend, Officer1, "Strong order book; the machine secures the loan.", Recommendation.Approve),
                new(D(4, 9), LoanAction.Approve, Approver1, "Within exposure limits."),
            ]),

        // Rejected on the officer's recommendation: total 6 days, bank 6 days.
        new(Raj, 25, TeknikSinar(900_000m, "Factory extension", 48),
            ["financial-statement.pdf"],
            [
                new(D(0, 9), LoanAction.Submit, Raj),
                new(D(1, 9), LoanAction.StartReview, Officer1),
                new(D(4, 15), LoanAction.Recommend, Officer1, "Amount is high relative to revenue and existing debt.", Recommendation.Reject),
                new(D(6, 9), LoanAction.Reject, Approver1, "Exposure would exceed the credit policy limit."),
            ]),

        // Rejected after an information request: total 9 days, 3 days Info Requested, bank 6 days.
        new(Aminah, 20, KedaiMaju(60_000m, "Working capital for festive season stock", 12),
            ["financial-statement.pdf"],
            [
                new(D(0, 9), LoanAction.Submit, Aminah),
                new(D(0, 11), LoanAction.StartReview, OfficerApprover),
                new(D(1, 9), LoanAction.RequestInfo, OfficerApprover, "Please upload bank statements for the last 6 months."),
                new(D(4, 9), LoanAction.Resubmit, Aminah, UploadFirst: "bank-statements.pdf"),
                new(D(4, 14), LoanAction.StartReview, OfficerApprover),
                new(D(7, 15), LoanAction.Recommend, OfficerApprover, "Irregular cash flow in the bank statements.", Recommendation.Reject),
                new(D(9, 9), LoanAction.Reject, Approver1, "Repayment capacity not demonstrated."),
            ]),

        // ----- In progress (one per status) -----

        // Pending Approval, recommended by officerapprover: shows the four-eyes rule
        // (officerapprover gets no approver actions; approver1 can decide).
        new(Aminah, 7, KedaiMaju(85_000m, "Cold room for fresh produce", 36),
            ["financial-statement.pdf", "cold-room-quotation.pdf"],
            [
                new(D(0, 9), LoanAction.Submit, Aminah),
                new(D(1, 10), LoanAction.StartReview, OfficerApprover),
                new(D(2, 16), LoanAction.Recommend, OfficerApprover, "Supplier quotation verified; stable sales.", Recommendation.Approve),
            ]),

        // Pending Approval, recommended by officer1.
        new(Raj, 8, TeknikSinar(300_000m, "Delivery lorry", 60),
            ["financial-statement.pdf"],
            [
                new(D(0, 9), LoanAction.Submit, Raj),
                new(D(1, 9), LoanAction.StartReview, Officer1),
                new(D(3, 15), LoanAction.Recommend, Officer1, "Good repayment history with existing lenders.", Recommendation.Approve),
            ]),

        // Info Requested: waiting for the applicant.
        new(Aminah, 6, KedaiMaju(35_000m, "Point-of-sale system upgrade", 18),
            ["financial-statement.pdf"],
            [
                new(D(0, 9), LoanAction.Submit, Aminah),
                new(D(1, 10), LoanAction.StartReview, Officer1),
                new(D(2, 11), LoanAction.RequestInfo, Officer1, "Please upload the supplier quotation for the POS system."),
            ]),

        // Under Review.
        new(Raj, 5, TeknikSinar(95_000m, "Forklift for the warehouse", 24),
            ["financial-statement.pdf"],
            [
                new(D(0, 9), LoanAction.Submit, Raj),
                new(D(1, 9), LoanAction.StartReview, Officer1),
            ]),

        // Submitted, not yet picked up. RM 250,000 keeps it outside the UAT-21 filter (RM 100,000 - 200,000).
        new(Raj, 3, TeknikSinar(250_000m, "Laser cutting machine", 36),
            ["financial-statement.pdf"],
            [
                new(D(0, 10), LoanAction.Submit, Raj),
            ]),

        // Draft: partly filled in, no documents. Invisible to staff.
        new(Aminah, 2,
            new LoanApplicationDetails("Kedai Maju Sdn Bhd", null, null, "Retail", null, 75_000m, "Renovation of the Klang shop", null),
            [],
            []),
    ];

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var userIds = new Dictionary<string, string>();
        foreach (var email in new[] { Aminah, Raj, Officer1, Approver1, OfficerApprover })
        {
            var user = await userManager.FindByEmailAsync(email);
            if (user is null)
            {
                logger.LogWarning("Demo user {Email} does not exist; demo applications were not created.", email);
                return;
            }
            userIds[email] = user.Id;
        }

        var created = 0;
        foreach (var demo in Applications)
        {
            var applicantId = userIds[demo.ApplicantEmail];
            var exists = await db.LoanApplications.AnyAsync(
                a => a.ApplicantId == applicantId && a.Details.Purpose == demo.Details.Purpose, cancellationToken);
            if (exists) continue;

            db.LoanApplications.Add(await BuildAsync(demo, userIds, cancellationToken));
            await db.SaveChangesAsync(cancellationToken);
            created++;
        }

        if (created > 0)
        {
            logger.LogInformation("Created {Count} demo loan applications.", created);
        }
    }

    private async Task<LoanApplication> BuildAsync(
        DemoApplication demo, Dictionary<string, string> userIds, CancellationToken cancellationToken)
    {
        // Day 0 at 09:00 Malaysia time, StartDaysAgo days before today.
        var today = BusinessClock.MalaysiaDate(timeProvider.GetUtcNow().UtcDateTime);
        var day0 = BusinessClock.StartOfMalaysianDayUtc(today.AddDays(-demo.StartDaysAgo)).AddHours(9);
        DateTime At(double hours) => day0.AddHours(hours);

        // Created the afternoon before the first submission, with its first documents.
        var createdAt = At(D(-1, 15));
        var application = LoanApplication.CreateDraft(
            new Actor(userIds[demo.ApplicantEmail], UserRole.Applicant), demo.Details, createdAt);
        foreach (var fileName in demo.Documents)
        {
            await AddDocumentAsync(application, fileName, createdAt, cancellationToken);
        }

        foreach (var step in demo.Steps)
        {
            var at = At(step.HoursAfterStart);
            if (step.UploadFirst is not null)
            {
                await AddDocumentAsync(application, step.UploadFirst, at, cancellationToken);
            }

            var actor = new Actor(userIds[step.ActorEmail], RoleFor(step.Action));
            switch (step.Action)
            {
                case LoanAction.Submit: application.Submit(actor, eligibility, at); break;
                case LoanAction.Resubmit: application.Resubmit(actor, eligibility, step.Comment, at); break;
                case LoanAction.StartReview: application.StartReview(actor, at); break;
                case LoanAction.RequestInfo: application.RequestInformation(actor, step.Comment, at); break;
                case LoanAction.Recommend: application.Recommend(actor, step.Recommendation!.Value, step.Comment, at); break;
                case LoanAction.Approve: application.Approve(actor, step.Comment, at); break;
                case LoanAction.Reject: application.Reject(actor, step.Comment, at); break;
                case LoanAction.ReturnForReview: application.ReturnForReview(actor, step.Comment, at); break;
                default: throw new InvalidOperationException($"Unsupported demo step {step.Action}.");
            }
        }

        return application;
    }

    private async Task AddDocumentAsync(
        LoanApplication application, string fileName, DateTime at, CancellationToken cancellationToken)
    {
        var content = DemoPdf.Create($"{application.Details.CompanyName} - {Path.GetFileNameWithoutExtension(fileName)}");
        var storedName = $"{Guid.NewGuid():N}.pdf";
        await storage.SaveAsync(storedName, new MemoryStream(content), cancellationToken);
        application.AddDocument(fileName, storedName, content.Length, at);
    }

    private static UserRole RoleFor(LoanAction action) => action switch
    {
        LoanAction.Submit or LoanAction.Resubmit => UserRole.Applicant,
        LoanAction.StartReview or LoanAction.RequestInfo or LoanAction.Recommend => UserRole.LoanOfficer,
        _ => UserRole.Approver,
    };
}
