using System.Net;
using Comandas.ServiceDefaults;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Comandas.ServiceDefaults.Tests;

/// <summary>What live and ready answer for each state of a readiness check.</summary>
public sealed class HealthEndpointsTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(HealthStatus.Healthy, HttpStatusCode.OK)]
    [InlineData(HealthStatus.Degraded, HttpStatusCode.ServiceUnavailable)] // regression (step 5.2): Degraded used to be 200
    [InlineData(HealthStatus.Unhealthy, HttpStatusCode.ServiceUnavailable)]
    public async Task Ready_IsOkOnlyWhenHealthy(HealthStatus readinessStatus, HttpStatusCode expected)
    {
        await using var app = await StartAppAsync(readinessStatus);

        var response = await app.GetTestClient().GetAsync(new Uri("/health/ready", UriKind.Relative), Ct);

        response.StatusCode.Should().Be(expected);
    }

    [Fact]
    public async Task Live_IgnoresTheReadinessChecks()
    {
        await using var app = await StartAppAsync(HealthStatus.Unhealthy);

        var response = await app.GetTestClient().GetAsync(new Uri("/health/live", UriKind.Relative), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK, "a dependency being down is no reason to restart the process");
    }

    private static async Task<WebApplication> StartAppAsync(HealthStatus readinessStatus)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddHealthChecks()
            .AddCheck("dependency", () => new HealthCheckResult(readinessStatus), tags: [HealthCheckTags.Readiness]);
        var app = builder.Build();
        app.MapDefaultHealthEndpoints();
        await app.StartAsync(Ct);
        return app;
    }
}
