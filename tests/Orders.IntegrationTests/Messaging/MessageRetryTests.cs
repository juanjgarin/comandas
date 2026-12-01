using Comandas.Contracts.Kitchen;
using Comandas.Orders.IntegrationTests.Api;
using MassTransit;
using MassTransit.Testing;
using MediatR;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Json;

namespace Comandas.Orders.IntegrationTests.Messaging;

/// <summary>
/// Step 4.12: what happens when a consumer FAILS. A broken rule fails the same way every time, so it goes straight
/// to the error queue; anything else may be bad luck (a RowVersion collision, the database restarting), so it is
/// tried again 4 times (100 ms → 2 s) before giving up. Either way the bus publishes a Fault for the message.
/// </summary>
public sealed class MessageRetryTests(OrdersApiFixture api) : IClassFixture<OrdersApiFixture>
{
    private const int AttemptsWithRetries = 5; // the first one + 4 retries (see MessagingRegistration)

    private static readonly DateTimeOffset Now = new(2026, 12, 1, 21, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task DomainException_IsNotRetried_AndFaults()
    {
        await using var factory = CountingFactory();
        var harness = factory.Services.GetTestHarness();
        var client = factory.CreateClient();
        var created = await client.PostAsJsonAsync("/api/orders", new { tableNumber = 95 }, Ct);
        var orderId = Guid.Parse(created.Headers.Location!.AbsolutePath.Split('/')[^1]); // Always set on a 201.

        // The kitchen reports on an order that was never confirmed: a broken rule (DomainException).
        await harness.Bus.Publish(new OrderReady(orderId, 95, Now), Ct);

        await WaitForFaultAsync(harness, orderId);
        await Task.Delay(TimeSpan.FromSeconds(2), Ct); // longer than the first retry intervals
        AttemptCounter.AttemptsFor(orderId).Should().Be(1, "retrying cannot fix a broken rule");
    }

    [Fact]
    public async Task OtherFailures_AreRetried_ThenFault()
    {
        await using var factory = CountingFactory();
        var harness = factory.Services.GetTestHarness();
        var unknownOrder = Guid.NewGuid();

        // Not found: maybe not saved yet. The retry policy cannot tell, so it tries again before giving up.
        await harness.Bus.Publish(new OrderReady(unknownOrder, 96, Now), Ct);

        await WaitForFaultAsync(harness, unknownOrder);
        AttemptCounter.AttemptsFor(unknownOrder).Should().Be(AttemptsWithRetries);
    }

    private WebApplicationFactoryWithCounting CountingFactory() => new(api);

    private static async Task WaitForFaultAsync(ITestHarness harness, Guid orderId)
    {
        for (var attempt = 0; attempt < 75; attempt++)
        {
            if (harness.Published.Select<Fault<OrderReady>>(Ct).Any(fault => fault.Context.Message.Message.OrderId == orderId))
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(200), Ct);
        }

        throw new TimeoutException("No Fault<OrderReady> was published in 15 s.");
    }

    /// <summary>The fixture's API plus the attempt counter in the MediatR pipeline (its own host and harness).</summary>
    private sealed class WebApplicationFactoryWithCounting(OrdersApiFixture api) : IAsyncDisposable
    {
        private readonly Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> _factory =
            api.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddTransient(typeof(IPipelineBehavior<,>), typeof(AttemptCountingBehavior<,>))));

        public IServiceProvider Services => _factory.Services;

        public HttpClient CreateClient() => _factory.CreateClient();

        public ValueTask DisposeAsync() => _factory.DisposeAsync();
    }
}
