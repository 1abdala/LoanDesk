namespace LoanDesk.Api.Hosting;

/// <summary>Serving the React app from the API, so the site and the API share one origin.</summary>
public static class WebAppHosting
{
    /// <summary>
    /// Any other path that is not a file returns index.html, so React Router can handle deep
    /// links such as /applications/{id} after a reload. Paths of the API, of OpenAPI and of
    /// Swagger are excluded: an unknown API path must stay a 404 problem response, and
    /// Swagger must not be reachable in Production, not even as the React page.
    /// </summary>
    public const string FallbackPattern = "{*path:nonfile:regex(^(?!(api|openapi|swagger)(/|$)).*$)}";

    /// <summary>
    /// Paths under /api, /openapi and /swagger that match no endpoint. Without this, the
    /// "authenticated by default" policy would answer 401 for them, which hides that the
    /// path does not exist; anonymous 404 is the honest answer, also for Swagger in Production.
    /// </summary>
    public const string NotFoundPattern = "{*path:regex(^(api|openapi|swagger)(/|$))}";

    public static void MapWebAppFallback(this WebApplication app)
    {
        app.MapFallbackToFile(FallbackPattern, "index.html").AllowAnonymous();
        app.MapFallback(NotFoundPattern, () => Results.NotFound()).AllowAnonymous(); // body added by UseStatusCodePages
    }
}
