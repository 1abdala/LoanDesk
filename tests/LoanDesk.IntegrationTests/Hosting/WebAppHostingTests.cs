using System.Net;
using LoanDesk.Api.Hosting;
using LoanDesk.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;

namespace LoanDesk.IntegrationTests.Hosting;

/// <summary>A factory whose wwwroot holds a stand-in React build.</summary>
public sealed class WebAppFactory : LoanDeskApiFactory
{
    public const string IndexMarker = "<div id=\"root\"></div>";
    private readonly string _webRoot = Path.Combine(Path.GetTempPath(), "loandesk-webroot", Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(Path.Combine(_webRoot, "assets"));
        File.WriteAllText(Path.Combine(_webRoot, "index.html"), $"<!doctype html><html><body>{IndexMarker}</body></html>");
        File.WriteAllText(Path.Combine(_webRoot, "assets", "app.js"), "console.log('app');");
        builder.UseWebRoot(_webRoot);
        base.ConfigureWebHost(builder);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(_webRoot)) Directory.Delete(_webRoot, recursive: true);
    }
}

/// <summary>One origin for the React app and the API, and the browser security headers.</summary>
public class WebAppHostingTests(WebAppFactory factory) : IClassFixture<WebAppFactory>
{
    [Theory]
    [InlineData("/")]
    [InlineData("/login")]
    [InlineData("/applications/3f2c6d0e-0000-4000-8000-000000000001")] // a deep link after a reload
    [InlineData("/my/applications/new")]
    public async Task Pages_of_the_React_app_return_index_html_without_a_token(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains(WebAppFactory.IndexMarker, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Built_files_are_served_without_a_token()
    {
        var response = await factory.CreateClient().GetAsync("/assets/app.js");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("console.log('app');", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/api/does-not-exist")]
    [InlineData("/api")]
    [InlineData("/openapi/v1.json")]
    [InlineData("/swagger")]
    [InlineData("/swagger/index.html")]
    [InlineData("/api/applications/report.json")]  // API prefix and file-like at once: still one 404, not ambiguous
    [InlineData("/assets/old-build.js")]           // BUG-006: a missing file is 404, not 401
    [InlineData("/favicon.ico")]
    public async Task Api_OpenApi_and_Swagger_paths_never_fall_back_to_the_React_app(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain(WebAppFactory.IndexMarker, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("GET", "/api/applications/review-queue")]
    [InlineData("GET", "/api/my/applications")]
    [InlineData("GET", "/api/dashboard")]
    [InlineData("POST", "/api/applications/3f2c6d0e-0000-4000-8000-000000000001/approve")]
    public async Task Api_endpoints_still_require_a_token(string method, string path)
    {
        var response = await factory.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/api/applications/review-queue")]
    public async Task Every_response_carries_the_security_headers(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        string Header(string name) => response.Headers.GetValues(name).Single();
        Assert.Equal(SecurityHeaders.ContentSecurityPolicy, Header("Content-Security-Policy"));
        Assert.Contains("frame-ancestors 'none'", Header("Content-Security-Policy"));
        Assert.DoesNotContain("unsafe-inline", Header("Content-Security-Policy"));
        Assert.Equal("nosniff", Header("X-Content-Type-Options"));
        Assert.Equal("DENY", Header("X-Frame-Options"));
        Assert.Equal("no-referrer", Header("Referrer-Policy"));
        Assert.Equal("camera=(), microphone=(), geolocation=()", Header("Permissions-Policy"));
    }
}

/// <summary>DemoData:Enabled is off by default and only the Azure demo app switches it on.</summary>
public class DemoDataTests
{
    private static IConfiguration Config(string? enabled) => new ConfigurationBuilder()
        .AddInMemoryCollection(enabled is null ? [] : [new(DemoDataSettings.EnabledSetting, enabled)])
        .Build();

    private static HostingEnvironment Env(string name) => new() { EnvironmentName = name };

    [Theory]
    [InlineData("Development", null, true)]
    [InlineData("Production", null, false)]
    [InlineData("Production", "false", false)]
    [InlineData("Production", "true", true)]
    [InlineData("Testing", null, false)]
    public void Seeding_runs_in_Development_or_when_enabled(string environment, string? enabled, bool expected) =>
        Assert.Equal(expected, DemoDataSettings.ShouldSeed(Env(environment), Config(enabled)));

    [Fact]
    public void The_shipped_appsettings_keep_it_off()
    {
        var shipped = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), optional: false)
            .Build();

        Assert.False(shipped.GetValue<bool>(DemoDataSettings.EnabledSetting));
        Assert.NotNull(shipped[DemoDataSettings.EnabledSetting]); // stated explicitly, not just missing
    }
}
