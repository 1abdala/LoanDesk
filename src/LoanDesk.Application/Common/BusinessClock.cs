namespace LoanDesk.Application.Common;

/// <summary>
/// Converts UTC timestamps to the bank's business date. Malaysia Time is UTC+8
/// all year (no daylight saving), so a fixed offset is exact (A-13).
/// </summary>
public static class BusinessClock
{
    public static readonly TimeSpan MalaysiaOffset = TimeSpan.FromHours(8);

    public static DateOnly MalaysiaDate(DateTime utc) => DateOnly.FromDateTime(utc + MalaysiaOffset);
}
