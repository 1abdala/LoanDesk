using System.ComponentModel.DataAnnotations;

namespace LoanDesk.Api.Admin;

public sealed record CreateUserRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MaxLength(100)] string TemporaryPassword,
    [Required, MinLength(1)] IReadOnlyList<string> Roles);

public sealed record UpdateRolesRequest(
    [Required, MinLength(1)] IReadOnlyList<string> Roles);

public sealed record UserSummary(string UserId, string Email, IReadOnlyList<string> Roles);
