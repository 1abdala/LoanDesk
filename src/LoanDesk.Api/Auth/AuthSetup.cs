using System.Text;
using LoanDesk.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace LoanDesk.Api.Auth;

public static class AuthSetup
{
    public const string RoleClaimType = "role";

    /// <summary>Identity (users, passwords, lockout), JWT validation and authorization policies.</summary>
    public static IServiceCollection AddLoanDeskAuth(this IServiceCollection services)
    {
        // ----- Users and passwords (ASP.NET Core Identity) -----
        // AddIdentityCore registers user/role management without cookie login.
        services
            .AddIdentityCore<IdentityUser>(options =>
            {
                // NFR-01: at least 8 characters with mixed character types.
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;

                options.User.RequireUniqueEmail = true;

                // Slows down password guessing: 5 wrong attempts lock the account for 15 minutes.
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.Lockout.AllowedForNewUsers = true;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<LoanDeskDbContext>()
            .AddSignInManager();

        // ----- JWT settings, validated when the app starts (fails fast if the key is missing) -----
        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddScoped<JwtTokenService>();

        // ----- Validate incoming tokens -----
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        // Configured through options so the values are read from the final configuration
        // (including user-secrets, environment variables and test overrides).
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;
                bearer.MapInboundClaims = false; // keep claim names as in the token ("sub", "role")
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30), // default is 5 minutes
                    NameClaimType = JwtRegisteredClaimNames.Sub,
                    RoleClaimType = RoleClaimType,
                };
            });

        // ----- Who may do what -----
        services.AddAuthorizationBuilder()
            // Secure by default: every endpoint requires a logged-in user unless it is
            // explicitly marked [AllowAnonymous] (FR-04).
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Policies.Applicant, p => p.RequireRole(Policies.Applicant))
            .AddPolicy(Policies.LoanOfficer, p => p.RequireRole(Policies.LoanOfficer))
            .AddPolicy(Policies.Approver, p => p.RequireRole(Policies.Approver))
            .AddPolicy(Policies.Admin, p => p.RequireRole(Policies.Admin))
            .AddPolicy(Policies.Staff, p => p.RequireRole(Policies.LoanOfficer, Policies.Approver));

        return services;
    }
}
