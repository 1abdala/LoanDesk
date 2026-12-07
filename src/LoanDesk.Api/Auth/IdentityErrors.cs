using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace LoanDesk.Api.Auth;

/// <summary>Turns Identity errors into a 400 ValidationProblemDetails, grouped by field.</summary>
public static class IdentityErrors
{
    public static IActionResult ToValidationProblem(ControllerBase controller, IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            if (error.Code is "DuplicateUserName" or "DuplicateEmail")
            {
                if (!controller.ModelState.ContainsKey("Email"))
                {
                    controller.ModelState.AddModelError("Email", "This email is already registered.");
                }
            }
            else if (error.Code.StartsWith("Password", StringComparison.Ordinal))
            {
                controller.ModelState.AddModelError("Password", error.Description);
            }
            else
            {
                controller.ModelState.AddModelError(string.Empty, error.Description);
            }
        }

        return controller.ValidationProblem();
    }
}
