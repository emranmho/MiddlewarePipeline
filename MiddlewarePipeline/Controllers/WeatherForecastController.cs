using Microsoft.AspNetCore.Mvc;

namespace MiddlewarePipeline.Controllers;

[ApiController]
[Route("[controller]")]
public class WeatherForecastController : ControllerBase
{
    private static readonly string[] Summaries =
    [
        "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
    ];

    [HttpGet(Name = "GetWeatherForecast")]
    public IEnumerable<WeatherForecast> Get()
    {
        return Enumerable.Range(1, 5).Select(index => new WeatherForecast
        {
            Date = DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
            TemperatureC = Random.Shared.Next(-20, 55),
            Summary = Summaries[Random.Shared.Next(Summaries.Length)]
        })
        .ToArray();
    }

    // -------------------------------------------------------------------------
    // DEMO: Global Exception Handler
    // -------------------------------------------------------------------------
    // Hit: GET /weatherforecast/throw  (with X-Api-Key: secret-key header)
    //
    // WITHOUT GlobalExceptionMiddleware: ASP.NET Core returns a 500 HTML page
    //   — not useful for API clients, and leaks implementation details.
    //
    // WITH GlobalExceptionMiddleware: the exception bubbles up through the
    //   pipeline, is caught at the top, and a structured JSON response is
    //   returned with status 500 — consistent with your API contract.
    //
    // Watch the console log — you will see the error logged with full stack
    //   trace server-side while the client only sees a clean JSON message.
    // -------------------------------------------------------------------------
    [HttpGet("throw")]
    public IActionResult ThrowException()
    {
        throw new InvalidOperationException(
            "This is a deliberate exception to demonstrate GlobalExceptionMiddleware. " +
            "It was thrown inside a controller action and caught at the top of the pipeline.");
    }

    // -------------------------------------------------------------------------
    // DEMO: HttpContext.Items — reading data set by an upstream middleware
    // -------------------------------------------------------------------------
    // Hit: GET /weatherforecast/items  (with X-Api-Key: secret-key header)
    //
    // ScopedDemoMiddleware (runs before this controller) stored values in
    // HttpContext.Items. This endpoint reads them back to prove that data
    // flows through the pipeline via Items without any direct coupling.
    //
    // This pattern is used to pass a decoded tenant ID, user info, or any
    // per-request context from authentication middleware to your controllers.
    // -------------------------------------------------------------------------
    [HttpGet("items")]
    public IActionResult ReadItems()
    {
        // Read values that ScopedDemoMiddleware put into HttpContext.Items
        var processedAt = HttpContext.Items["ScopedDemo.ProcessedAt"]?.ToString() ?? "not set";
        var requestId   = HttpContext.Items["ScopedDemo.RequestId"]?.ToString()   ?? "not set";

        return Ok(new
        {
            message     = "These values were stored in HttpContext.Items by ScopedDemoMiddleware (upstream)",
            processedAt,
            requestId,
            note        = "No direct coupling: the controller just reads from Items, " +
                          "it has no reference to ScopedDemoMiddleware."
        });
    }
}

