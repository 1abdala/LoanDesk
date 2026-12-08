namespace LoanDesk.Api.Hosting;

/// <summary>Browser security headers sent with every response (API and web pages alike).</summary>
public static class SecurityHeaders
{
    /// <summary>
    /// Only this site's own files may run or load: no inline scripts, no third-party sources,
    /// no framing. The React build needs nothing else (React sets styles through the DOM,
    /// which a CSP does not restrict).
    /// </summary>
    public const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; " +
        "connect-src 'self'; font-src 'self'; object-src 'none'; base-uri 'self'; " +
        "form-action 'self'; frame-ancestors 'none'";

    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";        // never guess a file's type (e.g. a download as HTML)
            headers.ContentSecurityPolicy = ContentSecurityPolicy;
            headers.XFrameOptions = "DENY";                 // older browsers: no framing (clickjacking)
            headers["Referrer-Policy"] = "no-referrer";     // application ids in URLs stay on this site
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            await next();
        });
}
