using Comandas.Orders.Application.Abstractions;
using Comandas.Orders.Application.Common;
using Comandas.Orders.Application.Common.Behaviors;
using Comandas.Orders.Application.Common.Events;
using Comandas.Orders.Domain.Discounts;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Comandas.Orders.Application;

/// <summary>Registers this layer's services. Each layer owns its registrations; the API only calls them.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Mediator: registers every IRequestHandler (commands and queries) in this assembly, so a new use case
        // needs no extra line here (Open/Closed). Handlers are transient and receive the request's scoped
        // repositories, read services and Unit of Work.
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddMediatR(config =>
        {
            config.RegisterServicesFromAssembly(assembly);

            // Pipeline (Decorator): every request goes through validation before reaching its handler.
            config.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        // Every AbstractValidator<T> in this assembly; the behavior receives the ones for its request type.
        services.AddValidatorsFromAssembly(assembly);

        // Observer: domain events become MediatR notifications; their handlers are found by the assembly scan above.
        services.AddScoped<IDomainEventDispatcher, MediatRDomainEventDispatcher>();

        // Discounts: the clock is a dependency (the real one here, a fake one in tests). TryAdd lets the host
        // provide its own TimeProvider first.
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IValidateOptions<DiscountOptions>, DiscountOptionsValidator>();
        services.AddOptions<DiscountOptions>().ValidateOnStart();

        // Singleton: the factory is stateless between calls (it only holds the clock and the configured strategies).
        services.AddSingleton<IDiscountFactory>(provider => new DiscountFactory(
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<IOptions<DiscountOptions>>().Value.ToPolicy()));

        return services;
    }
}
