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
    public const string NotFoundPattern = "{*path:nonfile:regex(^(api|openapi|swagger)(/|$))}";

    /// <summary>A file path (e.g. /assets/old-build.js) that is not in wwwroot: 404, not 401 (BUG-006).</summary>
    public const string MissingFilePattern = "{*path:file}";

    /// <remarks>
    /// The three patterns cannot overlap, which matters because two fallbacks matching the
    /// same path would be an ambiguous match (500): file vs nonfile splits on the route
    /// constraints themselves, and the first two split on the /api, /openapi, /swagger prefix.
    /// </remarks>
    public static void MapWebAppFallback(this WebApplication app)
    {
        app.MapFallbackToFile(FallbackPattern, "index.html").AllowAnonymous();
        // The 404 body (problem details) is added by UseStatusCodePages.
        app.MapFallback(NotFoundPattern, () => Results.NotFound()).AllowAnonymous();
        app.MapFallback(MissingFilePattern, () => Results.NotFound()).AllowAnonymous();
    }
}
