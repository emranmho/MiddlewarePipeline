namespace MiddlewarePipeline.Middleware;

// =====================================================================
// CONCEPT: IMiddleware — Factory-Based (Strongly-Typed) Middleware
// =====================================================================
// There are TWO ways to write class-based middleware in ASP.NET Core:
//
//   PATTERN 1 — Convention-based (what RequestTimingMiddleware uses):
//     - Constructor receives RequestDelegate
//     - Has InvokeAsync(HttpContext) method
//     - The framework creates ONE instance at startup and reuses it for all requests
//     - PROBLEM: Because it's a singleton, you CANNOT inject scoped services
//       (like DbContext, unit-of-work, per-request services) via the constructor.
//       If you try, you get a "cannot consume scoped service from singleton" error.
//
//   PATTERN 2 — IMiddleware interface (this file):
//     - Implements IMiddleware: InvokeAsync(HttpContext, RequestDelegate)
//     - The framework resolves a NEW instance from the DI container per request
//     - This means it is created fresh every request, like a scoped/transient service
//     - BENEFIT: You CAN inject scoped services — constructor injection works fully
//
// REQUIRED: Must be registered in DI (unlike convention-based middleware)
//   builder.Services.AddScoped<ScopedDemoMiddleware>();
//
//   Without this registration, UseMiddleware<ScopedDemoMiddleware>() throws:
//   "No service for type 'ScopedDemoMiddleware' has been registered."
//
// When to use IMiddleware over convention-based:
//   - You need a DbContext, a repository, a per-request cache, or any scoped service
//   - You want the middleware itself to be scoped (doesn't hold shared mutable state)
//
// Pipeline flow is identical to convention-based middleware — the only difference
// is how the framework creates the instance (DI factory vs. direct construction).
//
// HOW RequestDelegate is supplied:
//   Convention-based: injected in the constructor once at startup.
//   IMiddleware:      passed as a parameter to InvokeAsync on every call.
//                     This is why scoped injection works — no singleton constructor.
// =====================================================================

public class ScopedDemoMiddleware : IMiddleware
{
    // ✅ Can inject SCOPED services here — a new instance is created per request
    private readonly ILogger<ScopedDemoMiddleware> _logger;

    // In a real app you might inject: IMyRepository, AppDbContext, ICurrentUserService, etc.
    // Example (not wired up here, just to illustrate the concept):
    //   private readonly AppDbContext _db;
    //   public ScopedDemoMiddleware(ILogger<...> logger, AppDbContext db) { ... }

    public ScopedDemoMiddleware(ILogger<ScopedDemoMiddleware> logger)
    {
        _logger = logger;
    }

    // Note the signature difference vs convention-based:
    //   Convention-based:  InvokeAsync(HttpContext context)               — _next from constructor
    //   IMiddleware:       InvokeAsync(HttpContext context, RequestDelegate next) — next injected per call
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        // ---------------------------------------------------------------
        // DEMO: HttpContext.Items — passing data between middleware
        // ---------------------------------------------------------------
        // HttpContext.Items is a per-request Dictionary<object, object?>.
        // It is the correct way to share data between middleware components
        // without coupling them directly (no static state, no custom classes).
        //
        // Pattern:
        //   • Upstream middleware stores a value: context.Items["key"] = value;
        //   • Downstream middleware reads it:     var val = context.Items["key"];
        //
        // Lifetime: created when the request starts, destroyed when it ends.
        // Thread-safe for single-request read/write (no concurrent access per request).
        //
        // Real-world uses:
        //   - Store decoded API key / tenant ID after authentication middleware
        //   - Pass a correlation ID from request header to response header
        //   - Share parsed model data between middleware stages
        // ---------------------------------------------------------------

        // Step 1: store something in Items — downstream middleware will read it
        context.Items["ScopedDemo.ProcessedAt"] = DateTime.UtcNow.ToString("o");
        context.Items["ScopedDemo.RequestId"]   = context.TraceIdentifier;

        _logger.LogInformation(
            "[ScopedDemo/IMiddleware] Stored data in HttpContext.Items for TraceId={TraceId}",
            context.TraceIdentifier);

        // Pass control to the next middleware — same as convention-based
        await next(context);

        // On the way out, read back what was stored (to confirm Items survived the round-trip)
        var processedAt = context.Items["ScopedDemo.ProcessedAt"];
        _logger.LogInformation(
            "[ScopedDemo/IMiddleware] On response path — Items['ProcessedAt'] = {Value}",
            processedAt);
    }
}
