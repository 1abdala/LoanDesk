using System.Net;
using LoanDesk.IntegrationTests.Infrastructure;

namespace LoanDesk.IntegrationTests.Health;

// LoanDeskApiFactory starts the real API in memory, so the test sends real HTTP
// requests through the full middleware pipeline without a network port.
public class HealthEndpointTests(LoanDeskApiFactory factory) : IClassFixture<LoanDeskApiFactory>
{
    [Fact]
    public async Task Get_health_returns_200_and_healthy_when_database_is_reachable()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }
}
