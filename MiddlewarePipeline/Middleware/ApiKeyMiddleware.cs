namespace MiddlewarePipeline.Middleware;

// =====================================================================
// CONCEPT: Short-circuiting / Simulate request blocking
// =====================================================================
// Short-circuiting means: NOT calling await _next(context).
// When you skip _next, the entire rest of the pipeline is bypassed.
// The request never reaches your controllers or other middleware below.
//
// This is powerful for:
//   - Authentication / Authorization gates
//   - Rate limiting
//   - IP blocking
//   - Maintenance mode
//
// Short-circuit flow:
//
//   --> [ApiKeyMiddleware: checks header]
//         ✗ header missing/invalid → write 401, RETURN (pipeline stops here)
//         ✓ header valid           → await _next(context) → pipeline continues
//
// Contrast with app.Use that always calls next:
//   No short-circuit: request travels ALL the way through every middleware.
//   Short-circuit:    request is blocked at this point, response sent immediately.
//
// For demo purposes the key is hardcoded. In production, read from config:
//   _configuration["ApiKey"]
// =====================================================================

public class ApiKeyMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ApiKeyMiddleware> _logger;

    // Hardcoded for demo. Use: X-Api-Key: secret-key header to pass.
    private const string ValidApiKey = "secret-key";
    private const string HeaderName = "X-Api-Key";

    public ApiKeyMiddleware(RequestDelegate next, ILogger<ApiKeyMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Allow OpenAPI/Swagger endpoints through without a key
        if (context.Request.Path.StartsWithSegments("/openapi"))
        {
            await _next(context);
            return;
        }

        // Check if the API key header is present
        if (!context.Request.Headers.TryGetValue(HeaderName, out var providedKey))
        {
            _logger.LogWarning("[ApiKey] SHORT-CIRCUIT: Missing {Header} header on {Path}",
                HeaderName, context.Request.Path);

            // SHORT-CIRCUIT: write response and return WITHOUT calling _next
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsync(
                $"Unauthorized: Missing '{HeaderName}' header. Use: {HeaderName}: {ValidApiKey}");
            return; // <-- pipeline stops here, nothing below runs
        }

        // Check if the key value is correct
        if (!string.Equals(providedKey, ValidApiKey, StringComparison.Ordinal))
        {
            _logger.LogWarning("[ApiKey] SHORT-CIRCUIT: Invalid API key on {Path}", context.Request.Path);

            // SHORT-CIRCUIT: invalid key
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsync("Unauthorized: Invalid API key.");
            return; // <-- pipeline stops here
        }

        _logger.LogInformation("[ApiKey] Valid API key — passing request through");

        // Key is valid: call _next to continue through the pipeline
        await _next(context);
    }
}
