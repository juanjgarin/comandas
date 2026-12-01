using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;

namespace Comandas.Orders.IntegrationTests.Api;

/// <summary>
/// Step 3.1: logs are structured events (named properties, not just text), and every event of a request carries
/// the same TraceId that the client receives in ProblemDetails, so a reported error can be found in the logs.
/// </summary>
public sealed class StructuredLoggingTests(OrdersApiFixture api) : IClassFixture<OrdersApiFixture>, IAsyncDisposable
{
    private readonly CollectingSink _sink = new();
    private WebApplicationFactory<Program>? _factory;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task RequestLog_IsOneStructuredEventWithServiceName()
    {
        var client = CreateClient();

        var response = await client.PostAsJsonAsync("/api/orders", new { tableNumber = 51 }, Ct);

        var requestLog = await _sink.WaitForAsync(IsRequestLogFor("POST", "/api/orders"), Ct);
        Scalar(requestLog, "StatusCode").Should().Be((int)response.StatusCode);
        requestLog.Properties.Should().ContainKey("Elapsed");
        Scalar(requestLog, "ServiceName").Should().Be("orders-api", "set once in appsettings, added to every event");
    }

    [Fact]
    public async Task HealthyHealthChecks_AreNotLogged()
    {
        var client = CreateClient();

        await client.GetAsync("/health/live", Ct);
        await client.GetAsync("/api/menu", Ct);

        // Requests are logged in order: once the menu request is logged, the health request would be there too.
        await _sink.WaitForAsync(IsRequestLogFor("GET", "/api/menu"), Ct);
        _sink.Events.Where(IsRequestLogFor("GET", "/health/live")).Should().BeEmpty(
            "the orchestrator polls it every few seconds; a healthy answer is noise");
    }

    [Fact]
    public async Task EventsOfOneRequest_ShareTheTraceIdReturnedInProblemDetails()
    {
        var client = CreateClient();
        var created = await client.PostAsJsonAsync("/api/orders", new { tableNumber = 52 }, Ct);
        var orderUrl = created.Headers.Location!.AbsolutePath; // Always set on a 201.

        // Delivering a Created order is rejected (409); the client gets a traceId to report.
        var rejected = await client.PostAsync($"{orderUrl}/deliver", content: null, Ct);
        using var problem = JsonDocument.Parse(await rejected.Content.ReadAsStringAsync(Ct));
        var traceparent = problem.RootElement.GetProperty("traceId").GetString()!; // ProblemDetails always adds it.
        var traceId = traceparent.Split('-')[1]; // W3C traceparent: version-traceid-spanid-flags

        var requestLog = await _sink.WaitForAsync(IsRequestLogFor("POST", $"{orderUrl}/deliver"), Ct);

        Scalar(requestLog, "StatusCode").Should().Be(409);
        requestLog.TraceId.Should().NotBeNull();
        requestLog.TraceId!.Value.ToHexString().Should().Be(traceId, "the error the client sees can be found in the logs");
    }

    [Fact]
    public async Task DomainEventLog_CarriesTheOrderIdAsAProperty()
    {
        var client = CreateClient();

        var created = await client.PostAsJsonAsync("/api/orders", new { tableNumber = 53 }, Ct);
        var orderId = (await created.Content.ReadFromJsonAsync<CreatedBody>(Ct))!.Id; // 201 always has a body.

        var lifecycleLog = await _sink.WaitForAsync(
            logEvent => logEvent.MessageTemplate.Text.StartsWith("Order {OrderId} created", StringComparison.Ordinal)
                && Equals(Scalar(logEvent, "OrderId"), orderId),
            Ct);

        // A property, not text inside a sentence: log tools can filter "OrderId = ..." directly.
        Scalar(lifecycleLog, "TableNumber").Should().Be(53);
        lifecycleLog.TraceId.Should().NotBeNull("domain-event logs belong to the request that raised them");
    }

    public async ValueTask DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }
    }

    private HttpClient CreateClient()
    {
        // The same API, plus the collecting sink: Serilog adds every ILogEventSink registered in DI.
        _factory = api.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<ILogEventSink>(_sink)));
        return _factory.CreateClient();
    }

    private static Func<LogEvent, bool> IsRequestLogFor(string method, string path) =>
        logEvent => Equals(Scalar(logEvent, "RequestMethod"), method) && Equals(Scalar(logEvent, "RequestPath"), path);

    private static object? Scalar(LogEvent logEvent, string property) =>
        logEvent.Properties.TryGetValue(property, out var value) && value is ScalarValue scalar ? scalar.Value : null;

    private sealed record CreatedBody(Guid Id);
}
