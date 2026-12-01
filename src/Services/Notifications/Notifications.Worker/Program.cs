using Comandas.Notifications.Worker.Messaging;
using Comandas.Notifications.Worker.Sending;
using Comandas.ServiceDefaults;
using Serilog;

// Started as the container health probe? Answer and exit before building anything (same as every executable).
if (HealthProbe.IsRequested(args))
{
    Environment.ExitCode = await HealthProbe.RunAsync(args);
    return;
}

Log.Logger = LoggingSetup.CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    builder.AddStructuredLogging();

    builder.Services.Configure<NotificationOptions>(builder.Configuration.GetSection(NotificationOptions.SectionName));

    // Strategy: the one place that decides how notifications travel.
    builder.Services.AddSingleton<INotificationSender, LoggingEmailSender>();

    var rabbitMq = builder.Configuration.GetSection(RabbitMqOptions.SectionName).Get<RabbitMqOptions>() ?? new RabbitMqOptions();
    builder.Services.AddMessaging(rabbitMq);

    // The work happens in MassTransit's hosted service (a background service); HTTP only answers the health probes.
    builder.Services.AddHealthChecks();

    var app = builder.Build();
    app.MapDefaultHealthEndpoints();

    await app.RunAsync();
}
catch (Exception exception) when (exception is not HostAbortedException)
{
    Log.Fatal(exception, "Notifications worker stopped because of an unexpected error");
    Environment.ExitCode = 1;
}
finally
{
    await Log.CloseAndFlushAsync();
}
