namespace Comandas.Orders.Application.Common;

/// <summary>
/// Someone else changed the same data between our read and our save (optimistic concurrency).
/// Declared here so the API can react to it without knowing EF Core: Infrastructure translates its own
/// <c>DbUpdateConcurrencyException</c> into this one. The API maps it to HTTP 409.
/// </summary>
public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException()
    {
    }

    public ConcurrencyConflictException(string message)
        : base(message)
    {
    }

    public ConcurrencyConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
