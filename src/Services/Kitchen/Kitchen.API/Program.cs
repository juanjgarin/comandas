using Comandas.Kitchen.API.ErrorHandling;
using Comandas.Kitchen.API.RealTime;
using Comandas.Kitchen.Application.Abstractions;
using Comandas.Kitchen.Application;
using Comandas.Kitchen.Infrastructure;
using Comandas.Kitchen.Infrastructure.Messaging;
using Comandas.Kitchen.Infrastructure.Persistence;
using Comandas.ServiceDefaults;
using Comandas.ServiceDefaults.SqlServer;
using Serilog;

// Same hosting setup as Orders.API (logging, errors, health, resilient migrations), for its own bounded context.

// Started as the container health probe (step 4.11)? Answer and exit before building anything.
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

    builder.Services.Configure<DatabaseStartupOptions>(builder.Configuration.GetSection(DatabaseStartupOptions.SectionName));

    var connectionString = builder.Configuration.GetConnectionString("KitchenDb");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException(
            "Connection string 'KitchenDb' is missing. For local development set it with: " +
            "dotnet user-secrets set \"ConnectionStrings:KitchenDb\" \"<connection string>\" --project src/Services/Kitchen/Kitchen.API");
    }

    builder.Services.AddApplication();

    builder.Services.AddInfrastructure(connectionString);
    builder.Services.AddHealthChecks().AddSqlServerReadinessCheck<KitchenDbContext>(); // readiness: can it reach its database?

    // Kitchen consumes OrderConfirmed and announces OrderPreparationStarted / OrderReady through RabbitMQ.
    var rabbitMq = builder.Configuration.GetSection(RabbitMqOptions.SectionName).Get<RabbitMqOptions>() ?? new RabbitMqOptions();
    builder.Services.AddMessaging(rabbitMq);

    // Real time (step 5.1): ticket changes are pushed to the kitchen screens through SignalR.
    builder.Services.AddSignalR();
    builder.Services.AddScoped<IKitchenBoardNotifier, SignalRKitchenBoardNotifier>();

    builder.Services.AddControllers();
    builder.Services.AddOpenApi();
    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<ProblemDetailsExceptionHandler>();

    var app = builder.Build();

    await app.Services.MigrateDatabaseAsync<KitchenDbContext>();

    app.UseStructuredRequestLogging();
    app.UseExceptionHandler();
    app.UseStatusCodePages();

    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
        app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Comandas Kitchen API"));
        app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
    }

    app.MapControllers();
    app.MapHub<KitchenHub>(KitchenHub.Path);
    // /health/live and /health/ready, the same in every service (Comandas.ServiceDefaults).
    app.MapDefaultHealthEndpoints();

    await app.RunAsync();
}
catch (Exception exception) when (exception is not HostAbortedException)
{
    Log.Fatal(exception, "Kitchen API stopped because of an unexpected error");
    Environment.ExitCode = 1;
}
finally
{
    await Log.CloseAndFlushAsync();
}
