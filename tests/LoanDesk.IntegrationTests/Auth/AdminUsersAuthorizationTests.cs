using System.Net;
using System.Net.Http.Json;
using LoanDesk.Api.Admin;
using LoanDesk.Domain.Common;
using LoanDesk.IntegrationTests.Infrastructure;

namespace LoanDesk.IntegrationTests.Auth;

/// <summary>US-14 and FR-04: only Admins manage users; wrong role gets 403.</summary>
public class AdminUsersAuthorizationTests(LoanDeskApiFactory factory) : IClassFixture<LoanDeskApiFactory>
{
    [Fact]
    public async Task Anonymous_caller_gets_401()
    {
        var response = await factory.CreateClient().GetAsync("/api/admin/users");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(UserRole.Applicant)]
    [InlineData(UserRole.LoanOfficer)]
    [InlineData(UserRole.Approver)]
    public async Task Non_admin_roles_get_403(UserRole role)
    {
        var client = await factory.CreateClientAsAsync(role);

        var list = await client.GetAsync("/api/admin/users");
        var create = await client.PostAsJsonAsync("/api/admin/users",
            new { email = "x@test.demo", temporaryPassword = "Temp#Pass1", roles = new[] { "Admin" } });

        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Fact]
    public async Task Admin_creates_a_loan_officer_who_can_then_log_in_with_that_role()
    {
        var admin = await factory.CreateClientAsAsync(UserRole.Admin);
        var email = $"officer2-{Guid.NewGuid():N}@loandesk.demo";

        var response = await admin.PostAsJsonAsync("/api/admin/users",
            new { email, temporaryPassword = "Temp#Pass1", roles = new[] { "LoanOfficer" } });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var officer = await factory.CreateClientAsAsync(new TestUser("", email, "Temp#Pass1"));
        var me = await officer.GetFromJsonAsync<LoanDesk.Api.Auth.CurrentUserResponse>("/api/auth/me");
        Assert.Equal(["LoanOfficer"], me!.Roles);
    }

    [Fact]
    public async Task Unknown_role_name_is_rejected_with_400()
    {
        var admin = await factory.CreateClientAsAsync(UserRole.Admin);

        var response = await admin.PostAsJsonAsync("/api/admin/users",
            new { email = $"x-{Guid.NewGuid():N}@test.demo", temporaryPassword = "Temp#Pass1", roles = new[] { "SuperUser" } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Removed_role_is_gone_from_the_next_token()
    {
        // UAT-37: officerapprover loses the Approver role.
        var admin = await factory.CreateClientAsAsync(UserRole.Admin);
        var user = await factory.CreateUserAsync(UserRole.LoanOfficer, UserRole.Approver);

        var update = await admin.PutAsJsonAsync($"/api/admin/users/{user.Id}/roles", new { roles = new[] { "LoanOfficer" } });

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var summary = await update.Content.ReadFromJsonAsync<UserSummary>();
        Assert.Equal(["LoanOfficer"], summary!.Roles);

        var relogged = await factory.CreateClientAsAsync(user);
        var me = await relogged.GetFromJsonAsync<LoanDesk.Api.Auth.CurrentUserResponse>("/api/auth/me");
        Assert.Equal(["LoanOfficer"], me!.Roles);
    }

    [Fact]
    public async Task Admin_cannot_remove_their_own_admin_role()
    {
        var adminUser = await factory.CreateUserAsync(UserRole.Admin);
        var admin = await factory.CreateClientAsAsync(adminUser);

        var response = await admin.PutAsJsonAsync($"/api/admin/users/{adminUser.Id}/roles", new { roles = new[] { "LoanOfficer" } });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Updating_roles_of_an_unknown_user_returns_404()
    {
        var admin = await factory.CreateClientAsAsync(UserRole.Admin);

        var response = await admin.PutAsJsonAsync("/api/admin/users/does-not-exist/roles", new { roles = new[] { "LoanOfficer" } });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
