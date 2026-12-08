using LoanDesk.Domain.Common;
using LoanDesk.Domain.LoanApplications;
using static LoanDesk.UnitTests.Domain.TestData;

namespace LoanDesk.UnitTests.Domain;

/// <summary>FR-71 metrics, using the definitions and worked example in process-flow.md section 4.</summary>
public class ProcessingTimeTests
{
    // Now = 1 Dec 2026 01:00 UTC = 09:00 MYT.
    private static DateTime Day(int day, int hourMyt = 9) => Now.AddDays(day - 1).AddHours(hourMyt - 9);

    [Fact]
    public void Worked_example_gives_five_days_total_and_two_days_bank_time()
    {
        // Submitted 1 Dec 09:00, info requested 2 Dec 09:00, resubmitted 5 Dec 09:00, approved 6 Dec 09:00.
        var application = DraftReadyToSubmit();
        application.Submit(Applicant, Eligible, Day(1));
        application.StartReview(Officer, Day(1, 14));
        application.RequestInformation(Officer, "Please upload 2025 audited accounts.", Day(2));
        application.Resubmit(Applicant, Eligible, null, Day(5));
        application.StartReview(Officer, Day(5, 11));
        application.Recommend(Officer, Recommendation.Approve, "Healthy cash flow.", Day(5, 16));

        application.Approve(Approver, "Meets credit policy.", Day(6));

        Assert.Equal(Day(6), application.DecidedAtUtc);
        Assert.Equal(5.0, application.TotalProcessingDays);
        Assert.Equal(2.0, application.BankProcessingDays);
    }

    [Fact]
    public void Every_info_requested_period_is_excluded_from_bank_time()
    {
        var application = DraftReadyToSubmit();
        application.Submit(Applicant, Eligible, Day(1));
        application.StartReview(Officer, Day(1, 10));
        application.RequestInformation(Officer, "First question.", Day(1, 12));
        application.Resubmit(Applicant, Eligible, null, Day(2, 12));      // 1 day waiting
        application.StartReview(Officer, Day(2, 13));
        application.RequestInformation(Officer, "Second question.", Day(3));
        application.Resubmit(Applicant, Eligible, null, Day(3, 21));      // 12 hours waiting
        application.StartReview(Officer, Day(4));
        application.Recommend(Officer, Recommendation.Reject, "Weak cash flow.", Day(4, 15));

        application.Reject(Approver, "Exposure too high.", Day(5));

        Assert.Equal(4.0, application.TotalProcessingDays);
        Assert.Equal(2.5, application.BankProcessingDays);
    }

    [Fact]
    public void Without_an_info_request_bank_time_equals_total_time()
    {
        var application = InStatus(ApplicationStatus.PendingApproval); // every step at Now

        application.Reject(Approver, "Exposure too high.", Now.AddHours(36));

        Assert.Equal(1.5, application.TotalProcessingDays);
        Assert.Equal(1.5, application.BankProcessingDays);
    }

    [Theory]
    [InlineData(ApplicationStatus.Draft)]
    [InlineData(ApplicationStatus.InfoRequested)]
    [InlineData(ApplicationStatus.PendingApproval)]
    public void Undecided_applications_have_no_processing_times(ApplicationStatus status)
    {
        var application = InStatus(status);

        Assert.Null(application.DecidedAtUtc);
        Assert.Null(application.TotalProcessingDays);
        Assert.Null(application.BankProcessingDays);
    }

    [Fact]
    public void A_refused_decision_records_nothing()
    {
        var application = InStatus(ApplicationStatus.PendingApproval);

        Assert.Throws<DomainConflictException>(() => application.Approve(Officer, "Recommender tries to decide.", Day(3)));

        Assert.Null(application.DecidedAtUtc);
        Assert.Null(application.TotalProcessingDays);
    }
}
