using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace LoanDesk.IntegrationTests.Health;

// WebApplicationFactory starts the real API in memory, so the test sends
// real HTTP requests through the full middleware pipeline without a network port.
public class HealthEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Get_health_returns_200_ok()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
