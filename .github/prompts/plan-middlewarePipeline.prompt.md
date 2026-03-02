# Middleware Pipeline Learning Through Code

## Plan

This plan rewrites `Program.cs` and adds 3 focused middleware class files — each demonstrating a specific concept from the README. Concepts are introduced in dependency order: raw theory first, then practice, then `Use`/`Run`/`Map` distinctions woven throughout.

---

## Steps

### 1. Explain `RequestDelegate` inline in `Program.cs`
Add a richly commented block showing that `RequestDelegate` is simply `Func<HttpContext, Task>` — the building block of every middleware. Show the raw delegate form before any sugar:
```csharp
RequestDelegate handler = (HttpContext ctx) => ctx.Response.WriteAsync("Hello");
```

### 2. Demonstrate `Use`, `Run`, `Map` in `Program.cs`
- `app.Use(...)` — middleware that receives `next` and can call it (chaining). Show that code runs both *before* and *after* calling `next`.
- `app.Run(...)` — terminal middleware, no `next` parameter, ends the pipeline.
- `app.Map("/demo", ...)` — branches the pipeline for a specific path prefix.

### 3. Show order sensitivity with logging middleware in `Program.cs`
Register inline logging middleware early in the pipeline (before auth/routing), with a comment explaining *why* order matters — e.g., logging must come before auth so all requests are captured, not just authenticated ones.

### 4. Demonstrate short-circuiting in `Program.cs`
Show an inline `app.Use` that returns early (without calling `next`) based on a condition — e.g., reject requests containing a specific header, writing `403 Forbidden` and halting the pipeline.

### 5. Create `Middleware/RequestTimingMiddleware.cs`
Class-based middleware (with `IMiddleware` or constructor injection pattern). Records `Stopwatch` start before `_next(context)` and logs elapsed milliseconds after. Registered with `app.UseMiddleware<RequestTimingMiddleware>()`. Covers: *Write a custom middleware* + *Log request time*.

### 6. Create `Middleware/ResponseHeaderMiddleware.cs`
Class-based middleware that hooks into `context.Response.OnStarting(...)` to add custom headers (e.g., `X-Powered-By`, `X-Request-Id`) just before the response is sent. Covers: *Modify response headers*.

### 7. Create `Middleware/ApiKeyMiddleware.cs`
Class-based middleware that checks for an `X-Api-Key` header. If missing or invalid, short-circuits with `401 Unauthorized` and never calls `_next`. Covers: *Simulate request blocking*.

### 8. Final `Program.cs` assembly with order comments
Compose all middleware in a deliberate order with a comment block explaining *why* each sits where it does:
```
RequestTiming → ResponseHeader → ApiKey → (HTTPS/Auth/Controllers)
```
This ties together order sensitivity with every practice concept.

---

## Verification
- Run the app and hit `/weatherforecast` — should return data with custom response headers and timing logged.
- Hit `/weatherforecast` without `X-Api-Key` header — should get `401`.
- Hit `/map-demo` — should hit the `Map` branch.
- Hit `/run-demo` — should be terminated by `Run`.
- Check console output for request timing logs.

---

## Decisions
- Using constructor-injection style (`IMiddleware`) for class-based middleware over the convention-based style — it's cleaner and testable, better for learning.
- Keeping all `Use`/`Run`/`Map` demos inline in `Program.cs` so they're visible in one file, while practice middleware goes into its own `Middleware/` folder for structure.
- API key value will be hardcoded as `"secret-key"` for simplicity — no config needed.
