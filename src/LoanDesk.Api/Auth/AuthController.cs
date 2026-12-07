using LoanDesk.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;

namespace LoanDesk.Api.Auth;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    UserManager<IdentityUser> userManager,
    SignInManager<IdentityUser> signInManager,
    JwtTokenService tokenService) : ControllerBase
{
    private const string InvalidLogin = "Invalid email or password.";

    /// <summary>US-01: self-registration always creates an Applicant.</summary>
    [AllowAnonymous]
    [HttpPost("register")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        var user = new IdentityUser { UserName = request.Email, Email = request.Email };

        var result = await userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            return IdentityErrors.ToValidationProblem(this, result);
        }

        await userManager.AddToRoleAsync(user, nameof(UserRole.Applicant));
        return Created();
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null)
        {
            // Same answer as a wrong password, so the response does not reveal which emails exist.
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: InvalidLogin);
        }

        // Checks the password hash and counts failures towards the lockout limit.
        var result = await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: InvalidLogin);
        }

        var roles = (await userManager.GetRolesAsync(user)).Order().ToList();
        var token = tokenService.CreateToken(user, roles);

        return Ok(new LoginResponse(token.Token, token.ExpiresAtUtc, user.Id, user.Email!, roles));
    }

    /// <summary>Who am I? Read from the token, so it shows exactly what the API will authorize.</summary>
    [HttpGet("me")]
    [ProducesResponseType<CurrentUserResponse>(StatusCodes.Status200OK)]
    public ActionResult<CurrentUserResponse> Me() => new CurrentUserResponse(
        User.GetUserId(),
        User.FindFirst(JwtRegisteredClaimNames.Email)?.Value ?? string.Empty,
        User.FindAll(AuthSetup.RoleClaimType).Select(c => c.Value).Order().ToList());
}
