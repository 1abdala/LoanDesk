using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using LoanDesk.Api.Auth;
using LoanDesk.Domain.Common;
using LoanDesk.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace LoanDesk.IntegrationTests.Auth;

/// <summary>US-01 and NFR-01/02: registration, login, tokens.</summary>
public class AuthEndpointsTests(LoanDeskApiFactory factory) : IClassFixture<LoanDeskApiFactory>
{
    private readonly HttpClient _anonymous = factory.CreateClient();

    private static string NewEmail() => $"new-{Guid.NewGuid():N}@kedaimaju.demo";

    [Fact]
    public async Task Registered_user_can_log_in_and_is_an_applicant()
    {
        var email = NewEmail();

        var register = await _anonymous.PostAsJsonAsync("/api/auth/register", new { email, password = "Kedai#2026x" });
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var login = await _anonymous.PostAsJsonAsync("/api/auth/login", new { email, password = "Kedai#2026x" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.Equal(["Applicant"], body!.Roles);
        Assert.False(string.IsNullOrEmpty(body.AccessToken));

        _anonymous.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.AccessToken);
        var me = await _anonymous.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me");
        Assert.Equal(email, me!.Email);
        Assert.Equal(["Applicant"], me.Roles);
    }

    [Fact]
    public async Task Token_expires_after_the_configured_60_minutes()
    {
        var email = NewEmail();
        await _anonymous.PostAsJsonAsync("/api/auth/register", new { email, password = "Kedai#2026x" });
        var before = DateTime.UtcNow;

        var login = await _anonymous.PostAsJsonAsync("/api/auth/login", new { email, password = "Kedai#2026x" });
        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();

        var lifetime = body!.ExpiresAtUtc - before;
        Assert.InRange(lifetime.TotalMinutes, 59, 61);
    }

    [Fact]
    public async Task Registering_an_existing_email_returns_400_with_a_clear_message()
    {
        var existing = await factory.CreateUserAsync(UserRole.Applicant);

        var response = await _anonymous.PostAsJsonAsync("/api/auth/register", new { email = existing.Email, password = "Kedai#2026x" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["This email is already registered."], problem!.Errors["Email"]);
    }

    [Theory]
    [InlineData("abc")]          // too short, no upper case, digit or symbol
    [InlineData("kedai#2026x")]  // no upper case
    [InlineData("Kedai2026xx")]  // no symbol
    [InlineData("Kd#2026")]      // 7 characters - one below the minimum of 8
    public async Task Weak_password_is_rejected_with_password_errors(string password)
    {
        var response = await _anonymous.PostAsJsonAsync("/api/auth/register", new { email = NewEmail(), password });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.True(problem!.Errors.ContainsKey("Password"));
    }

    [Fact]
    public async Task Password_of_exactly_8_characters_with_mixed_types_is_accepted()
    {
        var response = await _anonymous.PostAsJsonAsync("/api/auth/register", new { email = NewEmail(), password = "Kd#2026x" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Invalid_email_format_is_rejected()
    {
        var response = await _anonymous.PostAsJsonAsync("/api/auth/register", new { email = "not-an-email", password = "Kedai#2026x" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_give_the_same_401_answer()
    {
        var user = await factory.CreateUserAsync(UserRole.Applicant);

        var wrongPassword = await _anonymous.PostAsJsonAsync("/api/auth/login", new { user.Email, password = "Wrong#Pass1" });
        var unknownEmail = await _anonymous.PostAsJsonAsync("/api/auth/login", new { email = NewEmail(), password = "Wrong#Pass1" });

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        var first = await wrongPassword.Content.ReadFromJsonAsync<ProblemDetails>();
        var second = await unknownEmail.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("Invalid email or password.", first!.Title);
        Assert.Equal(first.Title, second!.Title);
    }

    [Fact]
    public async Task Account_is_locked_after_five_wrong_passwords()
    {
        var user = await factory.CreateUserAsync(UserRole.Applicant);
        for (var i = 0; i < 5; i++)
        {
            await _anonymous.PostAsJsonAsync("/api/auth/login", new { user.Email, password = "Wrong#Pass1" });
        }

        // Correct password now fails as well, because the account is locked.
        var response = await _anonymous.PostAsJsonAsync("/api/auth/login", new { user.Email, user.Password });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Protected_endpoint_without_token_returns_401_problem_details()
    {
        var response = await _anonymous.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Tampered_token_is_rejected()
    {
        var client = await factory.CreateClientAsAsync(UserRole.Applicant);
        var token = client.DefaultRequestHeaders.Authorization!.Parameter!;
        var tampered = token[..^4] + (token.EndsWith("AAAA") ? "BBBB" : "AAAA"); // change the signature

        _anonymous.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tampered);
        var response = await _anonymous.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Expired_token_is_rejected()
    {
        // Same key and settings as the API, but issued 2 hours ago (60-minute lifetime).
        var options = Options.Create(new JwtOptions
        {
            Issuer = "LoanDesk", Audience = "LoanDesk", SigningKey = LoanDeskApiFactory.TestSigningKey, AccessTokenMinutes = 60,
        });
        var twoHoursAgo = new FixedTimeProvider(DateTimeOffset.UtcNow.AddHours(-2));
        var expired = new JwtTokenService(options, twoHoursAgo)
            .CreateToken(new IdentityUser { Id = "someone", Email = "someone@test.demo" }, ["Admin"]);

        _anonymous.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", expired.Token);
        var response = await _anonymous.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
