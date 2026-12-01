using Comandas.ServiceDefaults;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;

namespace Comandas.ServiceDefaults.Tests;

/// <summary>Step 4.11: the exit code Docker reads from <c>dotnet X.dll --health-probe</c>.</summary>
public sealed class HealthProbeTests
{
    [Theory]
    [InlineData(new[] { "--health-probe" }, true)]
    [InlineData(new[] { "--health-probe", "/health/live" }, true)]
    [InlineData(new string[0], false)]
    [InlineData(new[] { "--urls", "http://+:8080" }, false)]
    public void IsRequested_OnlyWhenTheFirstArgumentIsTheProbeFlag(string[] args, bool expected)
    {
        HealthProbe.IsRequested(args).Should().Be(expected);
    }

    [Theory]
    [InlineData(StatusCodes.Status200OK, 0)]
    [InlineData(StatusCodes.Status503ServiceUnavailable, 1)]
    public async Task CheckAsync_ReturnsZeroOnlyForASuccessStatus(int status, int expectedExitCode)
    {
        await using var server = await StartServerAsync(status);

        var exitCode = await HealthProbe.CheckAsync(new Uri($"{server.Address}/health/ready"));

        exitCode.Should().Be(expectedExitCode);
    }

    [Fact]
    public async Task RunAsync_PathWithoutLeadingSlash_ReturnsOneInsteadOfCrashing()
    {
        // Regression: Git Bash rewrites "/health/ready" into "C:/Program Files/Git/health/ready", which used to end
        // in an unhandled UriFormatException.
        var exitCode = await HealthProbe.RunAsync(["--health-probe", "C:/Program Files/Git/health/ready"]);

        exitCode.Should().Be(1);
    }

    [Fact]
    public async Task CheckAsync_WhenNothingListens_ReturnsOne()
    {
        string address;
        await using (var server = await StartServerAsync(StatusCodes.Status200OK))
        {
            address = server.Address;
        }

        var exitCode = await HealthProbe.CheckAsync(new Uri($"{address}/health/ready")); // the server is gone

        exitCode.Should().Be(1);
    }

    private static async Task<TestServer> StartServerAsync(int status)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        app.Run(context =>
        {
            context.Response.StatusCode = status;
            return Task.CompletedTask;
        });
        await app.StartAsync(TestContext.Current.CancellationToken);
        var address = app.Services.GetRequiredService<IServer>().Features.GetRequiredFeature<IServerAddressesFeature>().Addresses.Single();
        return new TestServer(app, address);
    }

    private sealed record TestServer(WebApplication App, string Address) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await App.StopAsync();
            await App.DisposeAsync();
        }
    }
}
