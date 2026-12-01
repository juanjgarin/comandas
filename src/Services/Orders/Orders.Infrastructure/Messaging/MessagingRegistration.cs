using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Infrastructure.Messaging.Consumers;
using Comandas.Orders.Infrastructure.Persistence;
using Comandas.SharedKernel.Domain;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;

namespace Comandas.Orders.Infrastructure.Messaging;

/// <summary>Registers MassTransit over RabbitMQ and the integration-event publisher.</summary>
public static class MessagingRegistration
{
    public static IServiceCollection AddMessaging(this IServiceCollection services, RabbitMqOptions rabbitMq)
    {
        ArgumentNullException.ThrowIfNull(rabbitMq);

        services.AddMassTransit(bus =>
        {
            bus.ConfigureOrdersBus();

            bus.UsingRabbitMq((context, rabbit) =>
            {
                rabbit.Host(rabbitMq.Host, rabbitMq.VirtualHost, host =>
                {
                    host.Username(rabbitMq.Username);
                    host.Password(rabbitMq.Password);
                });

                // One queue per consumer, named by the endpoint name formatter (see ConfigureOrdersBus).
                rabbit.ConfigureEndpoints(context);
            });

            // The bus has its own health check, but NOT as a readiness check: with the Outbox (step 4.3) the API keeps
            // serving requests while the broker is down, so a broker outage must not take the API out of rotation.
            bus.ConfigureHealthCheckOptions(health =>
            {
                health.Tags.Clear();
                health.Tags.Add("messaging");
            });
        });

        services.AddScoped<IIntegrationEventPublisher, MassTransitIntegrationEventPublisher>();
        return services;
    }

    /// <summary>
    /// Everything about the bus except the transport. Public so the test harness uses exactly the same configuration.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><b>Outbox</b> (D9, MassTransit's EF Core outbox): publishing inside a request writes an OutboxMessage row
    /// through the request's <see cref="OrdersDbContext"/>; it is committed with the business change and delivered
    /// afterwards, retrying while the broker is down.</item>
    /// <item><b>Consumers</b> of Menu's events keep the local catalog in sync (step 4.5); those of Kitchen's events
    /// move the order to InPreparation / Ready (step 4.8, choreography).</item>
    /// <item><b>Retries</b> (step 4.8): a failed message is tried again a few times before it goes to the error queue.
    /// Two kitchen reports for the same order can collide on its RowVersion; a retry re-reads the order and succeeds.
    /// A <see cref="DomainException"/> is a broken rule, not bad luck, so it is not retried.</item>
    /// <item><b>Inbox</b>: each consumer runs inside the same EF outbox, which records the ids of processed messages
    /// (InboxState) and skips a message delivered twice. Idempotent consumers, without writing that code ourselves.</item>
    /// <item><b>Queue names</b> are prefixed with the service ("orders-menu-item-created"), so every service that
    /// subscribes to the same event gets its own queue (publish/subscribe), instead of competing for one.</item>
    /// </list>
    /// </remarks>
    public static void ConfigureOrdersBus(this IBusRegistrationConfigurator bus)
    {
        ArgumentNullException.ThrowIfNull(bus);

        bus.AddOrdersOutbox();

        bus.SetEndpointNameFormatter(new KebabCaseEndpointNameFormatter(prefix: "orders", includeNamespace: false));

        bus.AddConfigureEndpointsCallback((context, _, endpoint) =>
        {
            // Retry OUTSIDE the outbox, so every attempt gets a fresh DbContext and transaction.
            endpoint.UseMessageRetry(retry =>
            {
                retry.Ignore<DomainException>();
                retry.Intervals(100, 500, 1000, 2000);
            });
            endpoint.UseEntityFrameworkOutbox<OrdersDbContext>(context);
        });

        bus.AddConsumer<MenuItemCreatedConsumer>();
        bus.AddConsumer<MenuItemPriceChangedConsumer>();
        bus.AddConsumer<MenuItemRemovedConsumer>();
        bus.AddConsumer<OrderPreparationStartedConsumer>();
        bus.AddConsumer<OrderReadyConsumer>();
    }

    /// <summary>
    /// Only the Outbox (safe to apply again). The test harness re-registers the scoped publish endpoint, so it must
    /// re-apply this to keep request publishes going through the Outbox; it must NOT re-apply
    /// <see cref="ConfigureOrdersBus"/>, which would add the Inbox filter a second time.
    /// </summary>
    public static void AddOrdersOutbox(this IBusRegistrationConfigurator bus)
    {
        ArgumentNullException.ThrowIfNull(bus);

        bus.AddEntityFrameworkOutbox<OrdersDbContext>(outbox =>
        {
            outbox.UseSqlServer();
            outbox.UseBusOutbox(); // publishes from outside consumers (our request handlers) also go through the outbox
            outbox.QueryDelay = TimeSpan.FromSeconds(1); // how often the delivery service looks for pending messages
        });
    }
}
