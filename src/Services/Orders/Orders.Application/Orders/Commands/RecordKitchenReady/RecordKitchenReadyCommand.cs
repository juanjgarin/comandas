namespace Comandas.Orders.Application.Orders.Commands.RecordKitchenReady;

/// <summary>
/// The kitchen reported that the order is ready (from <c>OrderReady</c>). Records a fact: idempotent, and it catches
/// up if the "started" report has not arrived yet.
/// </summary>
public sealed record RecordKitchenReadyCommand(Guid OrderId) : IOrderCommand;
