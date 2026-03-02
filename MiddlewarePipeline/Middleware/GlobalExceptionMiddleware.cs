using System.Net;
using System.Text.Json;

namespace MiddlewarePipeline.Middleware;

// =====================================================================
// CONCEPT: Global Exception Handling Middleware
// =====================================================================
// Any unhandled exception thrown by downstream middleware or controllers
// bubbles up through the pipeline. Without a top-level catch, ASP.NET Core
// returns a 500 with an HTML error page (very bad for APIs).
//
// Solution: place a try/catch middleware at the VERY TOP of the pipeline
// so it wraps every other middleware. It catches ALL exceptions and formats
// a consistent JSON error response — no raw stack traces leaked to clients.
//
// Pipeline flow:
//
//   --> [GlobalExceptionMiddleware: try {]
//         --> [RequestTiming]
//           --> [ResponseHeaders]
//             --> [ApiKey]
//               --> [Controller] ← throws Exception
//             <-- bubble up
//           <-- bubble up
//         <-- bubble up
//   <-- [GlobalExceptionMiddleware: } catch { write JSON 500 }]
//
// WHY at the very top?
//   Any middleware ABOVE the exception handler will NOT see exceptions from below.
//   Put it first so it covers the entire pipeline, including other middleware.
//
// IMPORTANT: This is the manual way to understand it deeply.
// ASP.NET Core also provides app.UseExceptionHandler("/error") which does the
// same thing via a built-in middleware — but knowing how to write it yourself
// is essential for custom error shapes (e.g. ProblemDetails, API contracts).
//
// To trigger this in the demo, call:
//   GET /weatherforecast/throw   (see WeatherForecastController)
// with a valid X-Api-Key: secret-key header. Without this middleware active,
// you'd get a raw 500 HTML page. With it, you get clean JSON.
// =====================================================================

public class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;

    public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            // Try to hand off to the rest of the pipeline
            await _next(context);
        }
        catch (Exception ex)
        {
            // Any exception thrown anywhere downstream lands here
            _logger.LogError(ex,
                "[GlobalException] Unhandled exception on {Method} {Path}",
                context.Request.Method,
                context.Request.Path);

            await WriteErrorResponseAsync(context, ex);
        }
    }

    private static async Task WriteErrorResponseAsync(HttpContext context, Exception ex)
    {
        // If the response has already started (headers sent), we cannot change the
        // status code or write a different body — log and abort.
        if (context.Response.HasStarted)
        {
            // Cannot modify headers after they've been sent — nothing we can do
            return;
        }

        context.Response.Clear();
        context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
        context.Response.ContentType = "application/json";

        // Return a structured JSON error — never expose raw ex.Message in production.
        // Use a generic message; log the real details server-side (done above via ILogger).
        var errorResponse = new
        {
            status = 500,
            error = "Internal Server Error",
            message = "An unexpected error occurred. Please try again later.",
            // In development you might include ex.Message — never in production
            detail = ex.Message, // remove this line in a real production API
            traceId = context.TraceIdentifier
        };

        var json = JsonSerializer.Serialize(errorResponse, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        await context.Response.WriteAsync(json);
    }
}
