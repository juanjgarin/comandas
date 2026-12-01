using Comandas.Menu.Application.Abstractions;
using Comandas.Menu.Infrastructure.Persistence;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;

namespace Comandas.Menu.Infrastructure.Messaging;

/// <summary>MassTransit over RabbitMQ, with the transactional Outbox (same approach as Orders, D9).</summary>
public static class MessagingRegistration
{
    public static IServiceCollection AddMessaging(this IServiceCollection services, RabbitMqOptions rabbitMq)
    {
        ArgumentNullException.ThrowIfNull(rabbitMq);

        services.AddMassTransit(bus =>
        {
            bus.AddMenuOutbox();
            bus.SetEndpointNameFormatter(new KebabCaseEndpointNameFormatter(prefix: "menu", includeNamespace: false));

            bus.UsingRabbitMq((context, rabbit) =>
            {
                rabbit.Host(rabbitMq.Host, rabbitMq.VirtualHost, host =>
                {
                    host.Username(rabbitMq.Username);
                    host.Password(rabbitMq.Password);
                });
                rabbit.ConfigureEndpoints(context);
            });

            // Not a readiness check: with the Outbox the API keeps working while the broker is down.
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
    /// Publishing writes an OutboxMessage row through the request's <see cref="MenuDbContext"/>; it is committed with
    /// the menu change and delivered afterwards. Public so the test harness can re-apply it.
    /// </summary>
    public static void AddMenuOutbox(this IBusRegistrationConfigurator bus)
    {
        ArgumentNullException.ThrowIfNull(bus);

        bus.AddEntityFrameworkOutbox<MenuDbContext>(outbox =>
        {
            outbox.UseSqlServer();
            outbox.UseBusOutbox();
            outbox.QueryDelay = TimeSpan.FromSeconds(1);
        });
    }
}
