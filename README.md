Middleware Pipeline (Very Important)

Understand:

- What is `RequestDelegate`
- How middleware chaining works
- Order sensitivity
- Short-circuiting requests

Practice:

- Write a custom middleware
- Log request time
- Modify response headers
- Simulate request blocking

Understand:

- Difference between `Use`, `Run`, `Map`

---

Additional Topics:

Understand:

- `UseWhen` / `MapWhen` — conditional branching on any predicate (headers, query string, HTTP method)
- Built-in middleware ordering rules — why `UseExceptionHandler` → `UseRouting` → `UseAuthentication` → `UseAuthorization` → endpoints order matters

Practice:

- `IMiddleware` interface (factory-based pattern) — the second way to write middleware; enables scoped service injection (e.g. `DbContext`) via DI
- Global exception handling middleware — catch all unhandled exceptions and return a structured error response
- `HttpContext.Items` — share data between middleware components within a single request without coupling them
- `IApplicationBuilder` extension methods — wrap `app.UseMiddleware<T>()` into clean `app.UseMyMiddleware()` extension methods (the real-world pattern)

---

If you understand middleware deeply, you understand ASP.NET Core.
