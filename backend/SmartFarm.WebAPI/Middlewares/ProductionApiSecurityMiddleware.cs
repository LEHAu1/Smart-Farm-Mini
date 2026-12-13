using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Hosting;

namespace SmartFarm.WebAPI.Middlewares;

/// <summary>
/// Adds browser hardening headers to API responses and bounds request bodies at the
/// application boundary. Endpoint-specific validators can impose smaller limits.
/// </summary>
public sealed class ProductionApiSecurityMiddleware(RequestDelegate next, IWebHostEnvironment environment)
{
    public const long MaxRequestBodyBytes = 6 * 1024 * 1024;

    public async Task InvokeAsync(HttpContext context)
    {
        var bodySizeFeature = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (bodySizeFeature is { IsReadOnly: false })
        {
            bodySizeFeature.MaxRequestBodySize = MaxRequestBodyBytes;
        }

        var headers = context.Response.Headers;
        headers.TryAdd("X-Content-Type-Options", "nosniff");
        headers.TryAdd("X-Frame-Options", "DENY");
        headers.TryAdd("Referrer-Policy", "no-referrer");
        headers.TryAdd("Permissions-Policy", "camera=(), microphone=(), geolocation=()");
        headers.TryAdd("Cross-Origin-Resource-Policy", "same-origin");

        // Swagger is Development-only and its inline UI needs a separate policy.
        // Production doesn't serve Swagger, so API responses can use a restrictive CSP.
        if (!environment.IsDevelopment())
        {
            headers.TryAdd("Content-Security-Policy",
                "default-src 'none'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'");
        }

        await next(context);
    }
}
