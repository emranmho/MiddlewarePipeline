using MiddlewarePipeline.Middleware;

// =============================================================================
// CONCEPT 1: What is RequestDelegate?
// =============================================================================
// RequestDelegate is the core building block of the entire ASP.NET Core
// middleware pipeline. Its type signature is:
//
//   delegate Task RequestDelegate(HttpContext context);
//   — equivalently: Func<HttpContext, Task>
//
// Every middleware receives one: "the next thing to call in the pipeline."
// When you write app.Use / app.Run / app.Map, you are composing a chain of
// RequestDelegate instances. The framework calls them in order for every request.
//
// Raw form (no syntactic sugar) — just to see it clearly:
//   RequestDelegate terminal = ctx => ctx.Response.WriteAsync("raw delegate");
//
// In practice you never write it that way; use app.Use / app.Run / app.Map below.
// =============================================================================

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

// =============================================================================
// IMiddleware (factory-based) REGISTRATION
// =============================================================================
// Convention-based middleware (like RequestTimingMiddleware) is NOT registered
// in DI — the framework instantiates it directly at startup.
//
// IMiddleware-based middleware MUST be registered in the DI container because
// the framework resolves it from DI on every request (like a scoped service).
//
// If you forget this line and call app.UseScopedDemo(), you get:
//   InvalidOperationException: No service for type 'ScopedDemoMiddleware'.
//
// Scoped  → new instance per HTTP request (most common for IMiddleware)
// Transient → new instance per use
// Singleton → one instance for app lifetime (defeats the point of IMiddleware)
// =============================================================================
builder.Services.AddScoped<ScopedDemoMiddleware>();

var app = builder.Build();

// =============================================================================
// CONCEPT 2 + 3: ORDER SENSITIVITY — why order of registration matters
// =============================================================================
// ASP.NET Core builds the pipeline in the EXACT ORDER you call Use/Run/Map.
// Think of it as a Russian doll: each middleware wraps everything after it.
//
//   Request  -->  [M1]  -->  [M2]  -->  [M3]  --> endpoint
//   Response <--  [M1]  <--  [M2]  <--  [M3]  <-- endpoint
//
// RULE: Put cross-cutting concerns (timing, logging, security) FIRST,
//       so they apply to ALL requests before anything else runs.
//
// Wrong order example — if you put ApiKeyMiddleware AFTER MapControllers,
// requests would reach your controllers before the key check ever runs.
//
// BUILT-IN MIDDLEWARE CORRECT ORDER (from Microsoft docs):
// ─────────────────────────────────────────────────────────
//  1. UseExceptionHandler / global exception middleware  ← outermost catch-all
//  2. UseHsts                                            ← security headers (prod only)
//  3. UseHttpsRedirection                                ← redirect HTTP → HTTPS
//  4. UseStaticFiles                                     ← short-circuits for .css/.js/images
//  5. UseRouting                                         ← matches URL to endpoint
//  6. UseCors                                            ← must be after routing, before auth
//  7. UseAuthentication                                  ← who are you?
//  8. UseAuthorization                                   ← are you allowed?
//  9. Custom middleware (timing, headers, API key, etc.) ← your own concerns
// 10. MapControllers / MapGet / endpoints               ← innermost: actual logic
//
// WHY does this order matter?
//   UseAuthentication before UseAuthorization:
//     Auth decodes the token (who you are) first, then AuthZ checks permissions.
//     Reverse them and the AuthZ check runs on an unauthenticated identity — wrong.
//   UseExceptionHandler first:
//     Must wrap everything so it catches exceptions from ALL layers below it.
//   UseRouting before UseCors/UseAuthorization:
//     These middleware need to know which endpoint was matched to apply the right policy.
// =============================================================================

// -----------------------------------------------------------------------------
// BRANCH 1 — app.Map: pipeline branching
// -----------------------------------------------------------------------------
// CONCEPT: app.Map
// Map branches the pipeline for a specific path prefix.
// Requests to /map-demo NEVER reach the middleware registered below (no fallthrough).
// The inner pipeline is completely separate from the main one.
// Use it for health checks, admin routes, or sub-applications.
app.Map("/map-demo", branch =>
{
    // This inner Use only runs for /map-demo requests
    branch.Use(async (context, next) =>
    {
        await context.Response.WriteAsync("[Map branch] Before next\n");
        await next(context);  // call the next middleware IN THE BRANCH
        await context.Response.WriteAsync("[Map branch] After next\n");
    });

    // Run terminates this branch — no further middleware is called
    branch.Run(async context =>
    {
        await context.Response.WriteAsync("[Map branch] Terminal Run — pipeline ends here for /map-demo\n");
    });
});

// -----------------------------------------------------------------------------
// CONCEPT: app.Run — terminal middleware
// -----------------------------------------------------------------------------
// Run does NOT receive a "next" parameter. It ALWAYS ends the pipeline.
// Any middleware registered AFTER a Run on the same branch is DEAD CODE —
// it will never be reached.
//
// Use Run only when you want to short-circuit unconditionally at that point.
app.Map("/run-demo", branch =>
{
    branch.Run(async context =>
    {
        await context.Response.WriteAsync(
            "app.Run: I am terminal. No next, no further middleware. Pipeline ends here.");
    });
});

// -----------------------------------------------------------------------------
// CONCEPT: app.Use — the standard chaining middleware
// -----------------------------------------------------------------------------
// Use receives TWO things: HttpContext and the next RequestDelegate.
// Calling await next(context) passes control forward through the pipeline.
// Code BEFORE next() runs on the way IN (request path).
// Code AFTER next() runs on the way OUT (response path).
//
// CONCEPT: Short-circuiting with app.Use
// NOT calling next() is "short-circuiting" — the rest of the pipeline is skipped.
// Here we block any request that contains the X-Blocked header:
app.Use(async (context, next) =>
{
    if (context.Request.Headers.ContainsKey("X-Blocked"))
    {
        // SHORT-CIRCUIT: do not call next — pipeline stops here
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsync(
            "403 Forbidden: Request was blocked by inline short-circuit middleware. " +
            "Remove the X-Blocked header to proceed.");
        return; // returning without calling next() is the short-circuit
    }

    // No block — pass the request to the next middleware
    await next(context);
});

// -----------------------------------------------------------------------------
// CONCEPT: app.MapWhen — branch on any predicate, does NOT rejoin main pipeline
// -----------------------------------------------------------------------------
// MapWhen is like Map but instead of matching a path prefix, it evaluates
// ANY boolean predicate against the HttpContext.
//
// KEY DIFFERENCE from Map:
//   Map    — matches a URL path prefix (e.g. "/admin")
//   MapWhen — matches ANY condition (header present, query string value, HTTP method, etc.)
//
// KEY DIFFERENCE from UseWhen (below):
//   MapWhen — the branch is SEPARATE. Requests that enter the branch NEVER
//             return to the main pipeline. It's a dead-end fork.
//   UseWhen — the branch REJOINS the main pipeline after the conditional logic runs.
//
// Use MapWhen when: you want a completely independent sub-pipeline for certain
// requests (e.g. health check endpoint, legacy API path, debug routes).
//
// Demo: branch when the query string contains ?debug=true
// Try: GET /weatherforecast?debug=true  (with X-Api-Key header)
app.MapWhen(
    predicate: context => context.Request.Query.ContainsKey("debug"),
    configuration: debugBranch =>
    {
        debugBranch.Run(async context =>
        {
            // This branch is completely separate — it does NOT continue to controllers.
            // Requests with ?debug=true are handled here and go no further.
            var info = new
            {
                message  = "MapWhen branch: matched because query contains 'debug'",
                path     = context.Request.Path.ToString(),
                query    = context.Request.QueryString.ToString(),
                method   = context.Request.Method,
                traceId  = context.TraceIdentifier,
                note     = "This request will NOT reach any controller — MapWhen is a dead-end fork."
            };
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(info);
        });
    });

// -----------------------------------------------------------------------------
// CONCEPT: app.UseWhen — conditional branch that REJOINS the main pipeline
// -----------------------------------------------------------------------------
// UseWhen evaluates a predicate. If true, the extra middleware runs.
// After the branch finishes, execution RETURNS to the main pipeline.
//
// This is the important difference vs MapWhen:
//   MapWhen: request enters branch → handled there → NEVER comes back
//   UseWhen: request enters branch → runs extra middleware → REJOINS main pipeline
//
// Use UseWhen when: you want ADDITIONAL processing for certain requests
// but still want them to reach your controllers/endpoints afterwards.
//
// Real-world example: log the full request body only for POST/PUT requests.
// Other example: add extra security header checks only for /api/* paths.
//
// Demo: add an extra log entry for POST requests only, then let them proceed normally.
app.UseWhen(
    predicate: context => context.Request.Method == HttpMethods.Post,
    configuration: postBranch =>
    {
        postBranch.Use(async (context, next) =>
        {
            // This runs ONLY for POST requests, but the request still continues
            // to the controllers afterwards — UseWhen rejoins the main pipeline.
            var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
            logger.LogInformation(
                "[UseWhen] POST-only middleware: {Path} — this runs then REJOINS main pipeline",
                context.Request.Path);

            // MUST call next() to continue — both through this branch AND back to main pipeline
            await next(context);
        });
    });

// =============================================================================
// CLASS-BASED MIDDLEWARE REGISTRATION (using IApplicationBuilder extension methods)
// =============================================================================
// Instead of calling app.UseMiddleware<T>() directly, we use extension methods
// defined in MiddlewareExtensions.cs. This is the real-world pattern — every
// built-in middleware (UseRouting, UseAuthentication, etc.) does exactly this.
//
// Order explanation — WHY each middleware sits where it does:
//
//   1. UseGlobalExceptionHandler — MUST be outermost: even ApiKeyMiddleware can throw.
//                                  If an exception fires before this, you get a raw 500.
//
//   2. UseRequestTiming          — Intentionally BEFORE the security gate.
//                                  You want to measure ALL requests, including rejected ones.
//                                  If 1000 req/sec arrive with bad API keys (an attack),
//                                  the timing data exposes it. Measuring only "good"
//                                  requests hides that signal completely.
//
//   3. UseResponseHeaders        — BEFORE ApiKey because it adds X-Request-Id to EVERY
//                                  response, including 401s. When a client gets rejected,
//                                  the trace ID in the response lets them correlate the
//                                  failure in your logs. Without it, debugging bad auth is hard.
//
//   4. UseApiKey                 — Security gate as early as legitimately possible.
//                                  Any middleware BELOW this only runs on authenticated requests.
//                                  Middleware ABOVE it (1-3) has a justified reason to run first.
//
//   5. UseScopedDemo             — AFTER the security gate on purpose.
//                                  No reason to run business/scoped logic on unauthenticated
//                                  requests. In a real app this would be TenantResolutionMiddleware,
//                                  CurrentUserMiddleware, etc. — all should sit behind the auth gate.
//
//   6. UseHttpsRedirection       — standard framework middleware
//   7. UseAuthorization          — standard framework middleware
//   8. MapControllers            — innermost: actual business logic
// =============================================================================

// 1. Must be FIRST — wraps everything, catches exceptions from all layers below
app.UseGlobalExceptionHandler();

// 2. Before security gate — measures ALL requests including rejected ones (ops/monitoring value)
app.UseRequestTiming();

// 3. Before security gate — adds X-Request-Id even to 401 responses (client debugging value)
app.UseResponseHeaders();

// 4. Security gate — rejects early; everything below only runs on authenticated requests
app.UseApiKey();

// 5. After security gate — no reason to run scoped/business logic on unauthenticated requests
//    In a real app: TenantResolutionMiddleware, CurrentUserMiddleware, etc. would live here
app.UseScopedDemo();

// Standard framework middleware
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();
