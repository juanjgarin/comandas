using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Serilog.Events;
using Serilog.Extensions.Hosting;
using Serilog.Formatting.Compact;

namespace Comandas.ServiceDefaults;

/// <summary>
/// Structured logging with Serilog: every log line is an event with named properties (OrderId, StatusCode,
/// Elapsed...) that log tools can filter and aggregate, instead of a sentence to grep.
/// </summary>
/// <remarks>
/// Every event carries the W3C TraceId of its request (the same "traceId" ProblemDetails returns), so one request
/// can be followed through the logs and, in phase 4, across services. ServiceName comes from configuration.
/// </remarks>
public static class LoggingSetup
{
    private const string TextTemplate =
        "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} <{SourceContext}> {TraceId}{NewLine}{Exception}";

    /// <summary>
    /// A minimal text logger for the static <c>Log.Logger</c>: it works BEFORE configuration is read, so a failure
    /// during startup (and the final fatal error) is logged. The application's own logger is built separately by
    /// <see cref="AddStructuredLogging"/>.
    /// </summary>
    public static ReloadableLogger CreateBootstrapLogger() =>
        new LoggerConfiguration()
            .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
            .CreateBootstrapLogger();

    public static WebApplicationBuilder AddStructuredLogging(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // An unknown value ("Jsno") fails at startup instead of silently falling back.
        var format = builder.Configuration.GetValue("LogFormat", LogFormat.Json);

        builder.Services.AddSerilog((services, logger) =>
        {
            logger
                .ReadFrom.Configuration(builder.Configuration) // levels, overrides, ServiceName: all overridable by env vars
                .ReadFrom.Services(services)                   // sinks registered in DI (tests use this to capture events)
                .Enrich.FromLogContext();

            if (format == LogFormat.Json)
            {
                // Rendered CLEF: the properties plus the rendered message ("@m"), the TraceId ("@tr") and SpanId ("@sp").
                logger.WriteTo.Console(new RenderedCompactJsonFormatter());
            }
            else
            {
                logger.WriteTo.Console(outputTemplate: TextTemplate, formatProvider: CultureInfo.InvariantCulture);
            }
        },
        // The app gets its OWN logger instead of reconfiguring the static bootstrap one. The static logger is
        // one per process, and can be reconfigured ("frozen") only once: integration tests host several copies
        // of this API in one process, and the second one would fail with "The logger is already frozen".
        preserveStaticLogger: true);

        return builder;
    }

    /// <summary>
    /// One summary event per request (method, path, status, elapsed ms) instead of ASP.NET's many lines.
    /// Must run before the exception handler, so it logs the FINAL status code (e.g. 409, not the exception).
    /// </summary>
    public static WebApplication UseStructuredRequestLogging(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.UseSerilogRequestLogging(options =>
        {
            // The app's logger, explicitly: by default the middleware writes to the static bootstrap logger.
            options.Logger = app.Services.GetRequiredService<Serilog.ILogger>();
            options.GetLevel = GetRequestLevel;
        });

        return app;
    }

    // Orchestrators call the health endpoints every few seconds: a healthy answer is noise (Verbose, below the
    // configured minimum); an unhealthy one is worth a warning. Everything else keeps Serilog's default levels.
    private static LogEventLevel GetRequestLevel(HttpContext httpContext, double elapsedMilliseconds, Exception? exception)
    {
        var status = httpContext.Response.StatusCode;

        if (httpContext.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase))
        {
            return status < StatusCodes.Status400BadRequest ? LogEventLevel.Verbose : LogEventLevel.Warning;
        }

        return exception is not null || status >= StatusCodes.Status500InternalServerError
            ? LogEventLevel.Error
            : LogEventLevel.Information;
    }
}
