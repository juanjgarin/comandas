using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Comandas.ServiceDefaults;

/// <summary>The two health endpoints every executable exposes, with the same meaning everywhere.</summary>
public static class HealthEndpoints
{
    /// <summary>
    /// <c>/health/live</c>: "is the process alive?" Runs NO checks: if a dependency is down, restarting won't help.
    /// <c>/health/ready</c>: "can it serve requests?" Runs the checks tagged <see cref="HealthCheckTags.Readiness"/>
    /// (none in the gateway). 200 only when Healthy; Degraded and Unhealthy are 503.
    /// </summary>
    /// <remarks>
    /// Why Degraded is "not ready" (step 5.2): ASP.NET answers Degraded with 200 by default. With RabbitMQ down,
    /// MassTransit reports the notifications worker's bus as Degraded, so the worker looked ready while it could not
    /// receive anything (found running it for real). Readiness is a yes/no question; anything short of Healthy is no.
    /// </remarks>
    public static IEndpointRouteBuilder MapDefaultHealthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        endpoints.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(HealthCheckTags.Readiness),
            ResultStatusCodes =
            {
                [HealthStatus.Healthy] = StatusCodes.Status200OK,
                [HealthStatus.Degraded] = StatusCodes.Status503ServiceUnavailable,
                [HealthStatus.Unhealthy] = StatusCodes.Status503ServiceUnavailable,
            },
        });

        return endpoints;
    }
}
