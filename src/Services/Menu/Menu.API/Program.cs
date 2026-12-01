using Comandas.Menu.API.ErrorHandling;
using Comandas.Menu.Application;
using Comandas.Menu.Application.Common;
using Comandas.Menu.Infrastructure;
using Comandas.Menu.Infrastructure.Messaging;
using Comandas.Menu.Infrastructure.Persistence;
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

    builder.Services.Configure<MenuOptions>(builder.Configuration.GetSection(MenuOptions.SectionName));
    builder.Services.Configure<DatabaseStartupOptions>(builder.Configuration.GetSection(DatabaseStartupOptions.SectionName));

    var connectionString = builder.Configuration.GetConnectionString("MenuDb");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException(
            "Connection string 'MenuDb' is missing. For local development set it with: " +
            "dotnet user-secrets set \"ConnectionStrings:MenuDb\" \"<connection string>\" --project src/Services/Menu/Menu.API");
    }

    builder.Services.AddApplication();

    // Redis for the menu cache (step 4.6). Empty = in-process cache, so the API also runs without Redis.
    builder.Services.AddInfrastructure(connectionString, builder.Configuration.GetConnectionString("Redis"));
    builder.Services.AddHealthChecks().AddSqlServerReadinessCheck<MenuDbContext>(); // readiness: can it reach its database?

    // Menu announces its changes (MenuItemCreated, MenuItemPriceChanged, MenuItemRemoved) through RabbitMQ.
    var rabbitMq = builder.Configuration.GetSection(RabbitMqOptions.SectionName).Get<RabbitMqOptions>() ?? new RabbitMqOptions();
    builder.Services.AddMessaging(rabbitMq);

    builder.Services.AddControllers();
    builder.Services.AddOpenApi();
    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<ProblemDetailsExceptionHandler>();

    var app = builder.Build();

    await app.Services.MigrateDatabaseAsync<MenuDbContext>();
    await app.Services.SeedSampleMenuAsync(); // announces every item, so Orders fills its catalog

    app.UseStructuredRequestLogging();
    app.UseExceptionHandler();
    app.UseStatusCodePages();

    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
        app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Comandas Menu API"));
        app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
    }

    app.MapControllers();
    // /health/live and /health/ready, the same in every service (Comandas.ServiceDefaults).
    app.MapDefaultHealthEndpoints();

    await app.RunAsync();
}
catch (Exception exception) when (exception is not HostAbortedException)
{
    Log.Fatal(exception, "Menu API stopped because of an unexpected error");
    Environment.ExitCode = 1;
}
finally
{
    await Log.CloseAndFlushAsync();
}
