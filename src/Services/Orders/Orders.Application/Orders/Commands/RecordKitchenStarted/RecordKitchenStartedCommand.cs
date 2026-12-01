namespace Comandas.Orders.Application.Orders.Commands.RecordKitchenStarted;

/// <summary>
/// The kitchen reported that it started cooking the order (from <c>OrderPreparationStarted</c>). Unlike
/// <c>StartOrderPreparationCommand</c> (a person asking), this records a fact, so a repeated report is not an error.
/// </summary>
public sealed record RecordKitchenStartedCommand(Guid OrderId) : IOrderCommand;
