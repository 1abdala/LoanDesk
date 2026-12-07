using System.Net.Http.Headers;
using System.Net.Http.Json;
using LoanDesk.Api.Auth;
using LoanDesk.Domain.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace LoanDesk.IntegrationTests.Infrastructure;

public sealed record TestUser(string Id, string Email, string Password);

public static class TestUsers
{
    public const string Password = "Test#Pass123";

    /// <summary>Creates a user with a unique email directly through Identity (test arrangement).</summary>
    public static async Task<TestUser> CreateUserAsync(this WebApplicationFactory<Program> factory, params UserRole[] roles)
    {
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

        var email = $"user-{Guid.NewGuid():N}@test.demo";
        var user = new IdentityUser { UserName = email, Email = email };
        var result = await userManager.CreateAsync(user, Password);
        Assert.True(result.Succeeded, string.Join(" ", result.Errors.Select(e => e.Description)));
        await userManager.AddToRolesAsync(user, roles.Select(r => r.ToString()));

        return new TestUser(user.Id, email, Password);
    }

    /// <summary>Logs in through the real login endpoint and returns a client that sends the token.</summary>
    public static async Task<HttpClient> CreateClientAsAsync(this WebApplicationFactory<Program> factory, TestUser user)
    {
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { user.Email, user.Password });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.AccessToken);
        return client;
    }

    public static async Task<HttpClient> CreateClientAsAsync(this WebApplicationFactory<Program> factory, params UserRole[] roles) =>
        await factory.CreateClientAsAsync(await factory.CreateUserAsync(roles));
}
