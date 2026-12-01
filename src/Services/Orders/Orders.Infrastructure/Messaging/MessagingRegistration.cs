using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Infrastructure.Persistence;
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
            bus.AddOrdersOutbox();

            bus.UsingRabbitMq((context, rabbit) =>
            {
                rabbit.Host(rabbitMq.Host, rabbitMq.VirtualHost, host =>
                {
                    host.Username(rabbitMq.Username);
                    host.Password(rabbitMq.Password);
                });

                // One queue per consumer, named by convention (consumers arrive in later steps).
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
    /// Transactional Outbox (decision D9: MassTransit's EF Core outbox). Publishing inside a request writes an
    /// OutboxMessage row through the request's <see cref="OrdersDbContext"/> instead of talking to RabbitMQ; the row
    /// is committed together with the business change, and a background service delivers it to the broker afterwards,
    /// retrying while the broker is down. Public so the test harness can use exactly the same configuration.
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
