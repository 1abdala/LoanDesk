using LoanDesk.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace LoanDesk.IntegrationTests.Auth;

/// <summary>
/// FR-04 safety net: lists every endpoint in the API and checks that only the
/// approved ones allow anonymous access. A new [AllowAnonymous] endpoint makes
/// this test fail until it is consciously added to the list below.
/// </summary>
public class EndpointSecurityTests(LoanDeskApiFactory factory) : IClassFixture<LoanDeskApiFactory>
{
    private static readonly string[] ApprovedAnonymousEndpoints =
    [
        "POST api/auth/login",
        "POST api/auth/register",
        "GET /health",
    ];

    [Fact]
    public void Only_approved_endpoints_allow_anonymous_access()
    {
        factory.CreateClient(); // start the app so endpoints are built
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();

        var anonymous = endpoints
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(Describe)
            .Order()
            .ToList();

        Assert.Equal(ApprovedAnonymousEndpoints.Order(), anonymous);
    }

    private static string Describe(RouteEndpoint endpoint)
    {
        var method = endpoint.Metadata.GetMetadata<Microsoft.AspNetCore.Routing.HttpMethodMetadata>()?.HttpMethods.FirstOrDefault() ?? "GET";
        return $"{method} {endpoint.RoutePattern.RawText}";
    }
}
