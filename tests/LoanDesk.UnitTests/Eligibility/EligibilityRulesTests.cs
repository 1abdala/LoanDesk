using LoanDesk.Application.Eligibility;
using LoanDesk.Domain.LoanApplications;
using Microsoft.Extensions.Options;

namespace LoanDesk.UnitTests.Eligibility;

/// <summary>FR-50 - FR-54 and the boundary values in US-04 / UAT-12 - UAT-16.</summary>
public class EligibilityRulesTests
{
    // 1 Dec 2026, 12:00 in Malaysia (04:00 UTC).
    private static readonly DateTime SubmittedAtUtc = new(2026, 12, 1, 4, 0, 0, DateTimeKind.Utc);

    private static EligibilityRules Rules(Action<EligibilityOptionsBuilder>? change = null)
    {
        var builder = new EligibilityOptionsBuilder();
        change?.Invoke(builder);
        return new EligibilityRules(Options.Create(builder.Build()));
    }

    /// <summary>The client-approved values from appsettings.json (A-01 - A-03).</summary>
    public sealed class EligibilityOptionsBuilder
    {
        public decimal MinAmount { get; set; } = 20_000m;
        public decimal MaxAmount { get; set; } = 1_000_000m;
        public int MinYears { get; set; } = 2;

        public EligibilityOptions Build() => new()
        {
            MinRequestedAmount = MinAmount, MaxRequestedAmount = MaxAmount,
            MinYearsInBusiness = MinYears, MinTenureMonths = 6, MaxTenureMonths = 60,
        };
    }

    private static LoanApplicationDetails Eligible() => new(
        "Kedai Maju Sdn Bhd", "202001012345", new DateOnly(2023, 1, 15), "Retail",
        850_000m, 150_000m, "Purchase of delivery van", 36);

    [Fact]
    public void Eligible_application_has_no_failures()
    {
        Assert.Empty(Rules().Check(Eligible(), SubmittedAtUtc));
    }

    [Theory]
    [InlineData("19999.99", false)]
    [InlineData("20000.00", true)]   // lower limit is inclusive
    [InlineData("1000000.00", true)] // upper limit is inclusive
    [InlineData("1000000.01", false)]
    public void Requested_amount_boundaries(string amount, bool eligible)
    {
        var details = Eligible() with { RequestedAmount = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture) };

        var failures = Rules().Check(details, SubmittedAtUtc);

        if (eligible) Assert.Empty(failures);
        else Assert.Equal(["Requested amount must be between RM 20,000 and RM 1,000,000."], failures);
    }

    [Theory]
    [InlineData(5, false)]
    [InlineData(6, true)]
    [InlineData(60, true)]
    [InlineData(61, false)]
    public void Tenure_boundaries(int months, bool eligible)
    {
        var failures = Rules().Check(Eligible() with { TenureMonths = months }, SubmittedAtUtc);

        if (eligible) Assert.Empty(failures);
        else Assert.Equal(["Tenure must be between 6 and 60 months."], failures);
    }

    [Theory]
    [InlineData("2024-11-30", true)]  // more than 2 years
    [InlineData("2024-12-01", true)]  // exactly 2 years on the submission date
    [InlineData("2024-12-02", false)] // one day short
    public void Company_age_boundaries(string incorporated, bool eligible)
    {
        var details = Eligible() with { DateOfIncorporation = DateOnly.Parse(incorporated) };

        var failures = Rules().Check(details, SubmittedAtUtc);

        if (eligible) Assert.Empty(failures);
        else Assert.Equal(["Company must have been trading for at least 2 years."], failures);
    }

    [Fact]
    public void Company_age_uses_the_malaysian_date_not_the_utc_date()
    {
        // 30 Nov 2026 16:30 UTC is already 1 Dec 2026 00:30 in Malaysia.
        var justAfterMidnightInMalaysia = new DateTime(2026, 11, 30, 16, 30, 0, DateTimeKind.Utc);
        var details = Eligible() with { DateOfIncorporation = new DateOnly(2024, 12, 1) };

        // With the UTC date (30 Nov) this company would be one day short of 2 years.
        Assert.Empty(Rules().Check(details, justAfterMidnightInMalaysia));
    }

    [Theory]
    [InlineData("2026-02-28", false)] // no 29 Feb in 2026: the anniversary is treated as 1 March
    [InlineData("2026-03-01", true)]
    public void Company_incorporated_on_29_february(string submittedOnMalaysianDate, bool eligible)
    {
        var details = Eligible() with { DateOfIncorporation = new DateOnly(2024, 2, 29) };
        var submitted = DateOnly.Parse(submittedOnMalaysianDate).ToDateTime(new TimeOnly(4, 0), DateTimeKind.Utc);

        Assert.Equal(eligible, Rules().Check(details, submitted).Count == 0);
    }

    [Fact]
    public void Every_failed_rule_is_reported_at_once()
    {
        // UAT-15: amount 5,000, tenure 72, incorporated 1 year ago.
        var details = Eligible() with
        {
            RequestedAmount = 5_000m, TenureMonths = 72, DateOfIncorporation = new DateOnly(2025, 12, 1),
        };

        var failures = Rules().Check(details, SubmittedAtUtc);

        Assert.Equal(3, failures.Count);
    }

    [Fact]
    public void Empty_fields_are_skipped_because_they_are_reported_as_missing_elsewhere()
    {
        Assert.Empty(Rules().Check(LoanApplicationDetails.Empty, SubmittedAtUtc));
    }

    [Fact]
    public void Thresholds_come_from_configuration()
    {
        var stricter = Rules(o => { o.MinAmount = 50_000m; o.MinYears = 3; });
        var details = Eligible() with { RequestedAmount = 30_000m, DateOfIncorporation = new DateOnly(2024, 6, 1) };

        Assert.Equal(
            ["Requested amount must be between RM 50,000 and RM 1,000,000.",
             "Company must have been trading for at least 3 years."],
            stricter.Check(details, SubmittedAtUtc));
    }
}
