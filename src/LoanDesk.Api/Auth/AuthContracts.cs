using System.ComponentModel.DataAnnotations;

namespace LoanDesk.Api.Auth;

public sealed record RegisterRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MaxLength(100)] string Password);

public sealed record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public sealed record LoginResponse(
    string AccessToken,
    DateTime ExpiresAtUtc,
    string UserId,
    string Email,
    IReadOnlyList<string> Roles);

public sealed record CurrentUserResponse(string UserId, string Email, IReadOnlyList<string> Roles);
