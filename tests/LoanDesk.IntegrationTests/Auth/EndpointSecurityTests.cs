using LoanDesk.Api.Hosting;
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
        // The React app's pages (index.html), and 404 for unknown /api, /openapi, /swagger and file paths.
        // Neither returns any data. (Fallbacks have no method metadata, so Describe shows GET.)
        $"GET {WebAppHosting.FallbackPattern}",
        $"GET {WebAppHosting.NotFoundPattern}",
        $"GET {WebAppHosting.MissingFilePattern}",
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

    [Fact]
    public void No_endpoint_can_change_the_audit_trail()
    {
        // FR-61 / US-12 #2: audit entries are only ever read. Any other method on a
        // timeline or audit route makes this test fail.
        factory.CreateClient();
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();

        var auditEndpoints = endpoints
            .Where(e => e.RoutePattern.RawText is { } route
                        && (route.Contains("timeline", StringComparison.OrdinalIgnoreCase)
                            || route.Contains("audit", StringComparison.OrdinalIgnoreCase)))
            .Select(Describe)
            .Order()
            .ToList();

        Assert.Equal(["GET api/applications/{id:guid}/timeline", "GET api/my/applications/{id:guid}/timeline"], auditEndpoints);
    }

    private static string Describe(RouteEndpoint endpoint)
    {
        var method = endpoint.Metadata.GetMetadata<Microsoft.AspNetCore.Routing.HttpMethodMetadata>()?.HttpMethods.FirstOrDefault() ?? "GET";
        return $"{method} {endpoint.RoutePattern.RawText}";
    }
}
