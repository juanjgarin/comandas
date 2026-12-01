using Comandas.Kitchen.Application.Common.Behaviors;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Comandas.Kitchen.Application;

/// <summary>Registers this layer's services. Each layer owns its registrations; the API only calls them.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddMediatR(config =>
        {
            config.RegisterServicesFromAssembly(assembly);
            config.AddOpenBehavior(typeof(ValidationBehavior<,>)); // same validation pipeline as Orders (step 2.9)
        });
        services.AddValidatorsFromAssembly(assembly);

        // Event timestamps (OccurredAt) come from the clock as a dependency (real here, fake in tests).
        services.TryAddSingleton(TimeProvider.System);

        return services;
    }
}
