using Comandas.Contracts.Kitchen;
using Comandas.Notifications.Worker.Messaging;
using Comandas.Notifications.Worker.Sending;
using MassTransit;
using MassTransit.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Comandas.Notifications.Tests;

/// <summary>
/// Step 5.2: an OrderReady becomes a notice for the floor staff, and a failing sender is retried with backoff before
/// the message is given up (Fault, error queue). Same consumer and retry policy as the worker, with shorter waits.
/// </summary>
public sealed class OrderReadyNotificationTests
{
    private static readonly DateTimeOffset ReadyAt = new(2026, 12, 1, 21, 30, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task OrderReady_SendsANoticeToTheFloorStaff()
    {
        var sender = new FlakySender(failures: 0);
        await using var provider = BuildProvider(sender);
        var harness = await StartAsync(provider);
        var orderId = Guid.NewGuid();

        await harness.Bus.Publish(new OrderReady(orderId, 7, ReadyAt), Ct);
        (await harness.Consumed.Any<OrderReady>(Ct)).Should().BeTrue();

        var notification = sender.Delivered.Should().ContainSingle().Subject;
        notification.Recipient.Should().Be("floor@test.example");
        notification.Subject.Should().Be("Table 7: order ready");
        notification.Body.Should().Contain(orderId.ToString());
    }

    [Fact]
    public async Task SenderFailsTwice_IsRetried_AndTheNoticeIsDeliveredOnce()
    {
        var sender = new FlakySender(failures: 2);
        await using var provider = BuildProvider(sender);
        var harness = await StartAsync(provider);

        await harness.Bus.Publish(new OrderReady(Guid.NewGuid(), 8, ReadyAt), Ct);
        await WaitUntilAsync(() => !sender.Delivered.IsEmpty);

        sender.Attempts.Should().Be(3, "two failures, then the third attempt delivers");
        sender.Delivered.Should().ContainSingle();
    }

    [Fact]
    public async Task SenderAlwaysFails_GivesUpAfterTheRetries_WithAFault()
    {
        var sender = new FlakySender(failures: int.MaxValue);
        await using var provider = BuildProvider(sender);
        var harness = await StartAsync(provider);

        await harness.Bus.Publish(new OrderReady(Guid.NewGuid(), 9, ReadyAt), Ct);

        (await harness.Published.Any<Fault<OrderReady>>(Ct)).Should().BeTrue("a message that cannot be handled ends in the error queue");
        sender.Attempts.Should().Be(1 + MessagingRegistration.RetryLimit);
        sender.Delivered.Should().BeEmpty();
    }

    private static ServiceProvider BuildProvider(INotificationSender sender) =>
        new ServiceCollection()
            .AddSingleton(sender)
            .AddSingleton(Options.Create(new NotificationOptions { FloorStaffRecipient = "floor@test.example" }))
            .AddMassTransitTestHarness(bus => bus.ConfigureNotificationsBus(firstRetryDelay: TimeSpan.FromMilliseconds(10)))
            .BuildServiceProvider(validateScopes: true);

    private static async Task<ITestHarness> StartAsync(IServiceProvider provider)
    {
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();
        return harness;
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 50 && !condition(); attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(100), Ct);
        }

        condition().Should().BeTrue("the expected state should be reached in 5 s");
    }
}
