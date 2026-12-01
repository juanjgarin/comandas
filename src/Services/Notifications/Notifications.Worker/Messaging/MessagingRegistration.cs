using Comandas.ServiceDefaults;
using MassTransit;

namespace Comandas.Notifications.Worker.Messaging;

/// <summary>MassTransit over RabbitMQ: one consumer, retried with exponential backoff.</summary>
public static class MessagingRegistration
{
    /// <summary>Retries after the first attempt, before the message goes to the error queue.</summary>
    public const int RetryLimit = 5;

    public static IServiceCollection AddMessaging(this IServiceCollection services, RabbitMqOptions rabbitMq)
    {
        ArgumentNullException.ThrowIfNull(rabbitMq);

        services.AddMassTransit(bus =>
        {
            bus.ConfigureNotificationsBus();

            bus.UsingRabbitMq((context, rabbit) =>
            {
                rabbit.Host(rabbitMq.Host, rabbitMq.VirtualHost, host =>
                {
                    host.Username(rabbitMq.Username);
                    host.Password(rabbitMq.Password);
                });
                rabbit.ConfigureEndpoints(context);
            });

            // Unlike the APIs, the broker IS this worker's only dependency: without it there is no work to do,
            // so the bus health check is its readiness.
            bus.ConfigureHealthCheckOptions(health =>
            {
                health.Tags.Clear();
                health.Tags.Add(HealthCheckTags.Readiness);
            });
        });

        return services;
    }

    /// <summary>Everything but the transport; public so the tests run the same consumer and retry policy.</summary>
    /// <remarks>
    /// Retries: an email provider fails in bursts (timeouts, rate limits), so the waits grow (by default 1 s, then
    /// longer, up to 16 s, 5 retries) before the message goes to the error queue (notifications-order-ready_error)
    /// for a person to look at. Tests pass a tiny first delay to keep the same shape without the wait.
    /// </remarks>
    public static void ConfigureNotificationsBus(this IBusRegistrationConfigurator bus, TimeSpan? firstRetryDelay = null)
    {
        ArgumentNullException.ThrowIfNull(bus);

        var first = firstRetryDelay ?? TimeSpan.FromSeconds(1);
        bus.SetEndpointNameFormatter(new KebabCaseEndpointNameFormatter(prefix: "notifications", includeNamespace: false));
        bus.AddConfigureEndpointsCallback((_, _, endpoint) =>
            endpoint.UseMessageRetry(retry => retry.Exponential(RetryLimit, first, first * 16, first)));
        bus.AddConsumer<OrderReadyConsumer>();
    }}
