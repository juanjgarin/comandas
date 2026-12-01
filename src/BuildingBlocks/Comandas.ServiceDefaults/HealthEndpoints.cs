using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Routing;

namespace Comandas.ServiceDefaults;

/// <summary>The two health endpoints every executable exposes, with the same meaning everywhere.</summary>
public static class HealthEndpoints
{
    /// <summary>
    /// <c>/health/live</c>: "is the process alive?" Runs NO checks: if a dependency is down, restarting won't help.
    /// <c>/health/ready</c>: "can it serve requests?" Runs the checks tagged <see cref="HealthCheckTags.Readiness"/>
    /// (none in the gateway). 200 Healthy / 503 Unhealthy.
    /// </summary>
    public static IEndpointRouteBuilder MapDefaultHealthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        endpoints.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(HealthCheckTags.Readiness),
        });

        return endpoints;
    }
}
