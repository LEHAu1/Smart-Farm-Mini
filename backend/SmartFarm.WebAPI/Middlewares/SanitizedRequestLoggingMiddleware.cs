using System.Diagnostics;

namespace SmartFarm.WebAPI.Middlewares;

/// <summary>
/// Emits operational request metadata without query strings, headers, bodies or exception messages.
/// Framework request-start logging is separately filtered in Program to avoid logging SignalR tokens.
/// </summary>
public sealed class SanitizedRequestLoggingMiddleware(RequestDelegate next, ILogger<SanitizedRequestLoggingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            await next(context);
        }
        finally
        {
            logger.LogInformation("HTTP {Method} {Path} returned {StatusCode} in {ElapsedMs} ms",
                context.Request.Method,
                context.Request.Path.Value ?? "/",
                context.Response.StatusCode,
                (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
    }
}
