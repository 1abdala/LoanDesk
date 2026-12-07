using LoanDesk.Api.Auth;
using LoanDesk.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LoanDesk.Api.Admin;

/// <summary>US-14: Admins create staff accounts and manage roles.</summary>
[ApiController]
[Route("api/admin/users")]
[Authorize(Policy = Policies.Admin)]
public sealed class AdminUsersController(UserManager<IdentityUser> userManager) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<UserSummary>> List()
    {
        var users = await userManager.Users.OrderBy(u => u.Email).ToListAsync();

        // One roles query per user is acceptable for a small staff list.
        var result = new List<UserSummary>();
        foreach (var user in users)
        {
            result.Add(await ToSummaryAsync(user));
        }
        return result;
    }

    [HttpPost]
    [ProducesResponseType<UserSummary>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(CreateUserRequest request)
    {
        if (!TryParseRoles(request.Roles, out var roles))
        {
            return ValidationProblem();
        }

        var user = new IdentityUser { UserName = request.Email, Email = request.Email, EmailConfirmed = true };
        var result = await userManager.CreateAsync(user, request.TemporaryPassword);
        if (!result.Succeeded)
        {
            return IdentityErrors.ToValidationProblem(this, result);
        }

        await userManager.AddToRolesAsync(user, roles);
        return StatusCode(StatusCodes.Status201Created, await ToSummaryAsync(user));
    }

    /// <summary>Replaces the user's roles. Takes effect at the user's next login (new token).</summary>
    [HttpPut("{userId}/roles")]
    [ProducesResponseType<UserSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateRoles(string userId, UpdateRolesRequest request)
    {
        if (!TryParseRoles(request.Roles, out var roles))
        {
            return ValidationProblem();
        }

        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "User not found.");
        }

        // Stops an admin from accidentally locking themselves (and maybe everyone) out.
        if (userId == User.GetUserId() && !roles.Contains(Policies.Admin))
        {
            return Problem(statusCode: StatusCodes.Status409Conflict,
                title: "You cannot remove the Admin role from your own account.");
        }

        var current = await userManager.GetRolesAsync(user);
        await userManager.RemoveFromRolesAsync(user, current.Except(roles));
        await userManager.AddToRolesAsync(user, roles.Except(current));

        return Ok(await ToSummaryAsync(user));
    }

    /// <summary>Accepts only the four LoanDesk role names (case-sensitive), without duplicates.</summary>
    private bool TryParseRoles(IReadOnlyList<string> requested, out List<string> roles)
    {
        roles = requested.Distinct().ToList();
        var valid = Enum.GetNames<UserRole>();
        foreach (var role in roles.Where(r => !valid.Contains(r)))
        {
            ModelState.AddModelError("Roles", $"Unknown role '{role}'. Valid roles: {string.Join(", ", valid)}.");
        }
        return ModelState.IsValid;
    }

    private async Task<UserSummary> ToSummaryAsync(IdentityUser user) =>
        new(user.Id, user.Email!, (await userManager.GetRolesAsync(user)).Order().ToList());
}
