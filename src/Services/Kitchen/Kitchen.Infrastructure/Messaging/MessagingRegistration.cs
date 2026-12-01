using Comandas.Kitchen.Application.Abstractions;
using Comandas.Kitchen.Infrastructure.Messaging.Consumers;
using Comandas.Kitchen.Infrastructure.Persistence;
using Comandas.SharedKernel.Domain;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;

namespace Comandas.Kitchen.Infrastructure.Messaging;

/// <summary>MassTransit over RabbitMQ: consumes OrderConfirmed, publishes through the Outbox (same approach as Orders).</summary>
public static class MessagingRegistration
{
    public static IServiceCollection AddMessaging(this IServiceCollection services, RabbitMqOptions rabbitMq)
    {
        ArgumentNullException.ThrowIfNull(rabbitMq);

        services.AddMassTransit(bus =>
        {
            bus.AddKitchenOutbox();

            // Queue "kitchen-order-confirmed": the kitchen's own copy of every OrderConfirmed (publish/subscribe).
            bus.SetEndpointNameFormatter(new KebabCaseEndpointNameFormatter(prefix: "kitchen", includeNamespace: false));

            // Inbox: OrderConfirmed is processed once even if RabbitMQ delivers it twice.
            // Retries (step 4.12, same policy as Orders): two copies of the same order processed at the same time both
            // pass the "ticket exists?" check and one hits the unique index; on retry the check sees the ticket and
            // returns. Retry OUTSIDE the outbox (fresh DbContext per attempt); a broken rule is not retried.
            bus.AddConfigureEndpointsCallback((context, _, endpoint) =>
            {
                endpoint.UseMessageRetry(retry =>
                {
                    retry.Ignore<DomainException>();
                    retry.Intervals(100, 500, 1000, 2000);
                });
                endpoint.UseEntityFrameworkOutbox<KitchenDbContext>(context);
            });
            bus.AddConsumer<OrderConfirmedConsumer>();
            bus.AddConsumer<OrderCancelledConsumer>();

            bus.UsingRabbitMq((context, rabbit) =>
            {
                rabbit.Host(rabbitMq.Host, rabbitMq.VirtualHost, host =>
                {
                    host.Username(rabbitMq.Username);
                    host.Password(rabbitMq.Password);
                });
                rabbit.ConfigureEndpoints(context);
            });

            bus.ConfigureHealthCheckOptions(health =>
            {
                health.Tags.Clear();
                health.Tags.Add("messaging");
            });
        });

        services.AddScoped<IIntegrationEventPublisher, MassTransitIntegrationEventPublisher>();
        return services;
    }

    /// <summary>Only the Outbox (the test harness re-applies it; see Orders' MessagingRegistration for why).</summary>
    public static void AddKitchenOutbox(this IBusRegistrationConfigurator bus)
    {
        ArgumentNullException.ThrowIfNull(bus);

        bus.AddEntityFrameworkOutbox<KitchenDbContext>(outbox =>
        {
            outbox.UseSqlServer();
            outbox.UseBusOutbox();
            outbox.QueryDelay = TimeSpan.FromSeconds(1);
        });
    }
}
