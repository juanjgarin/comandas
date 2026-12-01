using Comandas.Orders.Application.Abstractions;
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
}
