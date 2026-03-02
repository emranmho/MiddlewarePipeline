namespace MiddlewarePipeline.Middleware;

// =====================================================================
// CONCEPT: IApplicationBuilder Extension Methods
// =====================================================================
// Every built-in ASP.NET Core middleware is registered via an extension
// method: app.UseRouting(), app.UseAuthentication(), app.UseCors() ...
// None of them call app.UseMiddleware<T>() directly in your Program.cs.
//
// WHY do this?
//   1. Encapsulation — the caller only writes app.UseRequestTiming(),
//      not app.UseMiddleware<RequestTimingMiddleware>() everywhere.
//   2. Discoverability — IntelliSense shows all available middleware as
//      app.Use___ methods, just like the built-in ones.
//   3. Configuration — the extension can accept options, configure services,
//      or register multiple things in one call.
//   4. Testability — you can swap the implementation without touching
//      every call site.
//
// HOW: extend IApplicationBuilder with a static method.
//   The method takes `this IApplicationBuilder app` as the first parameter.
//   That means you call it as app.UseRequestTiming() — just like built-ins.
//
// Convention: always prefix with "Use" to match ASP.NET Core naming.
//
// In Program.cs you will see:
//   app.UseGlobalExceptionHandler();  ← instead of app.UseMiddleware<GlobalExceptionMiddleware>();
//   app.UseRequestTiming();           ← instead of app.UseMiddleware<RequestTimingMiddleware>();
//   ... etc.
// =====================================================================

public static class MiddlewareExtensions
{
    /// <summary>
    /// Registers GlobalExceptionMiddleware — catches all unhandled exceptions
    /// and returns a structured JSON error. MUST be first in the pipeline.
    /// </summary>
    public static IApplicationBuilder UseGlobalExceptionHandler(this IApplicationBuilder app)
        => app.UseMiddleware<GlobalExceptionMiddleware>();

    /// <summary>
    /// Registers RequestTimingMiddleware — logs elapsed time for every request.
    /// Place directly after exception handling so all timings are captured.
    /// </summary>
    public static IApplicationBuilder UseRequestTiming(this IApplicationBuilder app)
        => app.UseMiddleware<RequestTimingMiddleware>();

    /// <summary>
    /// Registers ResponseHeaderMiddleware — injects custom response headers
    /// (X-Powered-By, X-Request-Id, X-Response-Time) using OnStarting callback.
    /// </summary>
    public static IApplicationBuilder UseResponseHeaders(this IApplicationBuilder app)
        => app.UseMiddleware<ResponseHeaderMiddleware>();

    /// <summary>
    /// Registers ApiKeyMiddleware — validates the X-Api-Key header and
    /// short-circuits with 401 if missing or invalid.
    /// </summary>
    public static IApplicationBuilder UseApiKey(this IApplicationBuilder app)
        => app.UseMiddleware<ApiKeyMiddleware>();

    /// <summary>
    /// Registers ScopedDemoMiddleware — demonstrates IMiddleware (factory-based)
    /// and HttpContext.Items for sharing data between middleware.
    /// Must have ScopedDemoMiddleware registered in DI (AddScoped) to work.
    /// </summary>
    public static IApplicationBuilder UseScopedDemo(this IApplicationBuilder app)
        => app.UseMiddleware<ScopedDemoMiddleware>();
}
