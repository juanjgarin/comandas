using System.Collections.Concurrent;
using MediatR;

namespace Comandas.Kitchen.IntegrationTests.Messaging;

/// <summary>Stands in for MediatR: records what a consumer sends, runs nothing. Isolates the consumer's translation.</summary>
internal sealed class RecordingSender : ISender
{
    private readonly ConcurrentQueue<object> _sent = new();

    public IReadOnlyCollection<object> Sent => _sent;

    public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        _sent.Enqueue(request);
        return Task.FromResult(default(TResponse)!); // The consumers never read a response.
    }

    public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default)
        where TRequest : IRequest
    {
        _sent.Enqueue(request);
        return Task.CompletedTask;
    }

    public Task<object?> Send(object request, CancellationToken cancellationToken = default)
    {
        _sent.Enqueue(request);
        return Task.FromResult<object?>(null);
    }

    public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}
