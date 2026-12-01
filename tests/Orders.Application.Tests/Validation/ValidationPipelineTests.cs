using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Application.Orders.Commands.CreateOrder;
using Comandas.Orders.Application.Orders.Queries.GetOrders;
using Comandas.Orders.Application.Tests.Fakes;
using Comandas.Orders.Domain.Orders;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace Comandas.Orders.Application.Tests.Validation;

/// <summary>
/// The wiring, end to end through MediatR: AddApplication() registered exactly as in the API, with fakes in
/// place of Infrastructure. Proves an invalid request is rejected before reaching its handler.
/// </summary>
public sealed class ValidationPipelineTests : IAsyncDisposable
{
    private readonly InMemoryOrderRepository _orders = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly ServiceProvider _provider;
    private readonly AsyncServiceScope _scope;

    public ValidationPipelineTests()
    {
        var services = new ServiceCollection();
        services.AddApplication(); // RestaurantOptions keeps its default currency (EUR)
        services.AddSingleton<IOrderRepository>(_orders);
        services.AddSingleton<IUnitOfWork>(_unitOfWork);
        services.AddSingleton<IMenuItemRepository>(new InMemoryMenuItemRepository());
        services.AddSingleton<IOrderReadService>(new FakeOrderReadService());
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        // Like ASP.NET does per HTTP request: validators and handlers are resolved inside a scope.
        _scope = _provider.CreateAsyncScope();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ISender Sender => _scope.ServiceProvider.GetRequiredService<ISender>();

    [Fact]
    public async Task Send_InvalidCommand_IsRejectedBeforeTheHandler()
    {
        var act = () => Sender.Send(new CreateOrderCommand(TableNumber: 0), Ct);

        await act.Should().ThrowAsync<ValidationException>()
            .Where(exception => exception.Errors.Single().PropertyName == nameof(CreateOrderCommand.TableNumber));
        _orders.All.Should().BeEmpty("the handler never ran");
        _unitOfWork.SaveChangesCalls.Should().Be(0);
    }

    [Fact]
    public async Task Send_ValidCommand_ReachesTheHandler()
    {
        var orderId = await Sender.Send(new CreateOrderCommand(TableNumber: 5), Ct);

        _orders.All.Should().ContainSingle(order => order.Id == orderId);
    }

    [Fact]
    public async Task Send_InvalidQuery_IsRejectedToo()
    {
        var act = () => Sender.Send(new GetOrdersQuery(Status: (OrderStatus)42), Ct);

        await act.Should().ThrowAsync<ValidationException>();
    }

    public async ValueTask DisposeAsync()
    {
        await _scope.DisposeAsync();
        await _provider.DisposeAsync();
    }
}
