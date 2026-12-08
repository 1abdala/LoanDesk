using LoanDesk.Application.Common;
using LoanDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LoanDesk.Infrastructure.Identity;

/// <summary>One query for all users on a timeline (WHERE Id IN (...)), not one per entry.</summary>
internal sealed class UserDirectory(LoanDeskDbContext db) : IUserDirectory
{
    public async Task<IReadOnlyDictionary<string, string>> GetEmailsAsync(
        IReadOnlyCollection<string> userIds, CancellationToken cancellationToken) =>
        await db.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.Id) && u.Email != null)
            .ToDictionaryAsync(u => u.Id, u => u.Email!, cancellationToken);
}
