namespace LoanDesk.Application.Common;

/// <summary>Looks up display details of users (implemented over ASP.NET Core Identity).</summary>
public interface IUserDirectory
{
    /// <summary>Email per user id; ids that no longer exist are missing from the result.</summary>
    Task<IReadOnlyDictionary<string, string>> GetEmailsAsync(IReadOnlyCollection<string> userIds, CancellationToken cancellationToken);
}
