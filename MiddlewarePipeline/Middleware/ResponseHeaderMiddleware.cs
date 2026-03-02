namespace MiddlewarePipeline.Middleware;

// =====================================================================
// CONCEPT: Modify response headers
// =====================================================================
// Response headers must be set BEFORE the response body starts writing,
// because HTTP sends headers first. Once the first byte of the body is
// flushed to the client, headers are locked.
//
// context.Response.OnStarting(...) registers a callback that fires
// just before ASP.NET Core sends the HTTP headers to the client.
// This is the safe, reliable place to add/modify response headers.
//
// WHY NOT just set headers after await _next(context)?
//   For simple cases it works, but if the downstream middleware already
//   started streaming the response, headers are already sent and adding
//   them would throw an exception. OnStarting() is the correct pattern.
//
// Headers added here will be visible in browser DevTools → Network tab.
// =====================================================================

public class ResponseHeaderMiddleware
{
    private readonly RequestDelegate _next;

    public ResponseHeaderMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Register a callback that runs just before response headers are sent.
        // At this point headers are still modifiable — safe to add/change them.
        context.Response.OnStarting(() =>
        {
            // Add custom headers to every response
            context.Response.Headers["X-Powered-By"] = "MiddlewarePipeline-Demo";
            context.Response.Headers["X-Request-Id"] = context.TraceIdentifier;
            context.Response.Headers["X-Response-Time"] = DateTime.UtcNow.ToString("o");

            return Task.CompletedTask;
        });

        // Continue to the next middleware — response headers will be set
        // automatically via the OnStarting callback before the response flushes.
        await _next(context);
    }
}
