using Microsoft.AspNetCore.SignalR;

namespace Comandas.Kitchen.API.RealTime;

/// <summary>
/// Observer over the network (step 5.1): kitchen screens connect here (<c>/hubs/kitchen</c>, WebSockets when
/// available) and are pushed every ticket change. Clients only listen; they act through the HTTP API, so every change
/// still goes through the same validated use cases.
/// </summary>
/// <remarks>
/// One process keeps its own connections. With several Kitchen instances, a backplane (e.g. Redis) would be needed so
/// a change on one instance reaches screens connected to another; one instance is enough here.
/// </remarks>
public sealed class KitchenHub : Hub<IKitchenBoardClient>
{
    public const string Path = "/hubs/kitchen";
}
