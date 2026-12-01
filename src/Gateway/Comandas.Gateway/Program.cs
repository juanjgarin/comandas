using Comandas.ServiceDefaults;

// API Gateway pattern (step 4.10): clients talk to ONE address; YARP forwards each request to the service that owns
// its path. Routes and service addresses are configuration ("ReverseProxy" in appsettings.json, overridden by
// environment variables in compose), so moving a service changes a setting, not the clients or this code.

// Started as the container health probe (step 4.11)? Answer and exit before building anything.
if (HealthProbe.IsRequested(args))
{
    Environment.ExitCode = await HealthProbe.RunAsync(args);
    return;
}

var builder = WebApplication.CreateBuilder(args);

// Same structured logging as the services (ServiceName "gateway"): one event per forwarded request, with its TraceId.
builder.AddStructuredLogging();

builder.Services.AddReverseProxy().LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

// Live = the process answers. Ready = it can forward; the gateway has no dependencies of its own (each service
// reports its own readiness), so both are the same here.
builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseStructuredRequestLogging();
app.MapDefaultHealthEndpoints();
app.MapReverseProxy();

await app.RunAsync();

/// <summary>Entry point; public so the tests can host the gateway with WebApplicationFactory.</summary>
public partial class Program;
