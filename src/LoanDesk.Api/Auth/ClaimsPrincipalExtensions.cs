using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace LoanDesk.Api.Auth;

public static class ClaimsPrincipalExtensions
{
    /// <summary>The Identity user id from the token's "sub" claim.</summary>
    public static string GetUserId(this ClaimsPrincipal user) =>
        user.FindFirstValue(JwtRegisteredClaimNames.Sub)
        ?? throw new InvalidOperationException("Authenticated user has no 'sub' claim.");
}
