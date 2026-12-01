using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Application.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Testing;

namespace Comandas.Orders.Application.Tests;

/// <summary>
/// The Application layer wired exactly as the API wires it (<c>AddApplication()</c>), with fakes in place of
/// Infrastructure and a fake logger in place of the host's logging. <see cref="Services"/> is a scope, like the
/// one ASP.NET creates per HTTP request.
/// </summary>
internal sealed class ApplicationTestHost : IAsyncDisposable
{
    private readonly ServiceProvider _provider;
    private readonly AsyncServiceScope _scope;

    public ApplicationTestHost(Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddApplication(); // RestaurantOptions keeps its default currency (EUR)
        services.AddFakeLogging();
        services.AddSingleton<IOrderRepository>(Orders);
        services.AddSingleton<IUnitOfWork>(UnitOfWork);
        services.AddSingleton<IMenuItemRepository>(new InMemoryMenuItemRepository());
        services.AddSingleton<IOrderReadService>(new FakeOrderReadService());
        services.AddSingleton<IIntegrationEventPublisher>(Publisher);
        configure?.Invoke(services);

        // ValidateOnBuild: a missing registration fails here, as it would at API startup.
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        _scope = _provider.CreateAsyncScope();
    }

    public InMemoryOrderRepository Orders { get; } = new();

    public FakeUnitOfWork UnitOfWork { get; } = new();

    public RecordingIntegrationEventPublisher Publisher { get; } = new();

    public IServiceProvider Services => _scope.ServiceProvider;

    public FakeLogCollector Logs => _provider.GetFakeLogCollector();

    public async ValueTask DisposeAsync()
    {
        await _scope.DisposeAsync();
        await _provider.DisposeAsync();
    }
}
