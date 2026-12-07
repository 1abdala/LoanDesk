namespace LoanDesk.Application.Common;

/// <summary>
/// Converts UTC timestamps to the bank's business date. Malaysia Time is UTC+8
/// all year (no daylight saving), so a fixed offset is exact (A-13).
/// </summary>
public static class BusinessClock
{
    public static readonly TimeSpan MalaysiaOffset = TimeSpan.FromHours(8);

    public static DateOnly MalaysiaDate(DateTime utc) => DateOnly.FromDateTime(utc + MalaysiaOffset);

    /// <summary>The UTC moment at which the given Malaysian date starts (00:00 MYT = 16:00 UTC the day before).</summary>
    public static DateTime StartOfMalaysianDayUtc(DateOnly date) =>
        DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue) - MalaysiaOffset, DateTimeKind.Utc);
}
