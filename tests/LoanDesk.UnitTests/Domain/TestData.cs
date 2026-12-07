using LoanDesk.Domain.Common;
using LoanDesk.Domain.LoanApplications;

namespace LoanDesk.UnitTests.Domain;

/// <summary>Fictional users and a builder that moves an application to any status.</summary>
internal static class TestData
{
    public static readonly DateTime Now = new(2026, 12, 1, 1, 0, 0, DateTimeKind.Utc);

    public static readonly Actor Applicant = new("aminah", UserRole.Applicant);
    public static readonly Actor Officer = new("officer1", UserRole.LoanOfficer);
    public static readonly Actor Approver = new("approver1", UserRole.Approver);
    public static readonly Actor OfficerApprover = new("officerapprover", UserRole.Approver);

    /// <summary>Eligibility stub for domain tests; the real rules have their own tests.</summary>
    public static readonly IEligibilityPolicy Eligible = new StubEligibility([]);

    public sealed class StubEligibility(IReadOnlyList<string> failures) : IEligibilityPolicy
    {
        public IReadOnlyList<string> Check(LoanApplicationDetails details, DateTime submittedAtUtc) => failures;
    }

    public static LoanApplicationDetails CompleteDetails() => new(
        CompanyName: "Kedai Maju Sdn Bhd",
        SsmRegistrationNumber: "202001012345",
        DateOfIncorporation: new DateOnly(2023, 12, 1),
        Industry: "Retail",
        AnnualRevenue: 850_000m,
        RequestedAmount: 150_000m,
        Purpose: "Purchase of delivery van",
        TenureMonths: 36);

    public static LoanApplication DraftReadyToSubmit()
    {
        var application = LoanApplication.CreateDraft(Applicant, CompleteDetails(), Now);
        application.AddDocument("financial-statement.pdf", "stored-1.pdf", 1_000_000, Now);
        return application;
    }

    /// <summary>Creates an application and moves it along the main path to the given status.</summary>
    public static LoanApplication InStatus(ApplicationStatus status)
    {
        var application = DraftReadyToSubmit();
        if (status == ApplicationStatus.Draft) return application;

        application.Submit(Applicant, Eligible, Now);
        if (status == ApplicationStatus.Submitted) return application;

        application.StartReview(Officer, Now);
        if (status == ApplicationStatus.UnderReview) return application;

        if (status == ApplicationStatus.InfoRequested)
        {
            application.RequestInformation(Officer, "Please upload 2025 audited accounts.", Now);
            return application;
        }

        application.Recommend(Officer, Recommendation.Approve, "Healthy cash flow.", Now);
        if (status == ApplicationStatus.PendingApproval) return application;

        if (status == ApplicationStatus.Approved)
        {
            application.Approve(Approver, "Meets credit policy.", Now);
            return application;
        }

        application.Reject(Approver, "Exposure too high.", Now);
        return application;
    }
}
