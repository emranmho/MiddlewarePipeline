using System.Diagnostics;

namespace MiddlewarePipeline.Middleware;

// =====================================================================
// CONCEPT: Write a custom middleware + Log request time
// =====================================================================
// A class-based middleware follows one of two patterns:
//
//   1. Convention-based: has InvokeAsync(HttpContext) + receives RequestDelegate via constructor
//   2. IMiddleware interface: implements InvokeAsync(HttpContext, RequestDelegate)
//
// We use pattern 1 here (most common in real codebases).
//
// RequestDelegate is the core type: Func<HttpContext, Task>
// It represents the NEXT middleware in the pipeline.
// Calling await _next(context) passes control forward through the pipeline.
//
// Pipeline flow with this middleware:
//
//   --> [RequestTimingMiddleware - START: start stopwatch]
//         --> [next middleware(s)]
//         <-- [response flows BACK through here]
//   <-- [RequestTimingMiddleware - END: log elapsed time]
//
// The code AFTER await _next(context) runs on the way BACK,
// after the entire downstream pipeline has completed.
// =====================================================================

public class RequestTimingMiddleware
{
    // RequestDelegate = Func<HttpContext, Task>
    // It is the "rest of the pipeline" after this middleware.
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestTimingMiddleware> _logger;

    // ASP.NET Core injects RequestDelegate and any registered services here.
    public RequestTimingMiddleware(RequestDelegate next, ILogger<RequestTimingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    // InvokeAsync is called by the framework for every HTTP request.
    public async Task InvokeAsync(HttpContext context)
    {
        // --- Code here runs BEFORE the next middleware (on the way IN) ---
        var stopwatch = Stopwatch.StartNew();

        _logger.LogInformation(
            "[RequestTiming] --> {Method} {Path} started",
            context.Request.Method,
            context.Request.Path);

        // Hand control to the next middleware in the pipeline.
        // Everything AFTER this line runs on the way BACK (after response is generated).
        await _next(context);

        // --- Code here runs AFTER all downstream middleware completes (on the way OUT) ---
        stopwatch.Stop();

        _logger.LogInformation(
            "[RequestTiming] <-- {Method} {Path} completed in {ElapsedMs}ms | Status: {StatusCode}",
            context.Request.Method,
            context.Request.Path,
            stopwatch.ElapsedMilliseconds,
            context.Response.StatusCode);
    }
}
