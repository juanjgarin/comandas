namespace Comandas.Orders.API.Contracts;

// HTTP request/response bodies: the shape of the API, kept apart from the use cases they feed.
// Their contents are validated on the command they become (FluentValidation in the MediatR pipeline),
// not here, so every entry point to a use case gets the same validation.

public sealed record CreateOrderRequest(int TableNumber);

public sealed record AddItemRequest(Guid MenuItemId, int Quantity);

public sealed record ChangeLineQuantityRequest(int Quantity);

/// <summary>Optional manual percentage (e.g. staff discount); without it only automatic discounts compete.</summary>
public sealed record ApplyDiscountRequest(decimal? ManualPercentage);

public sealed record CreatedResponse(Guid Id);

public sealed record AddItemResponse(Guid LineId);
