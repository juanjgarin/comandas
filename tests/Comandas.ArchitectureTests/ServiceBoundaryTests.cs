using Assembly = System.Reflection.Assembly;

namespace Comandas.ArchitectureTests;

/// <summary>
/// Rules between services (bounded contexts): a service never references another service's projects; they
/// communicate only through the integration events in Comandas.Contracts. Plus the Menu service's layer rules.
/// </summary>
public sealed class ServiceBoundaryTests
{
    private static readonly string[] OrdersAssemblies = ["Orders.Domain", "Orders.Application", "Orders.Infrastructure", "Orders.API"];
    private static readonly string[] MenuAssemblies = ["Menu.Domain", "Menu.Application", "Menu.Infrastructure", "Menu.API"];
    private static readonly string[] KitchenAssemblies = ["Kitchen.Domain", "Kitchen.Application", "Kitchen.Infrastructure", "Kitchen.API"];
    private static readonly string[] NotificationsAssemblies = ["Notifications.Worker"];

    /// <summary>Every assembly of every service, paired with the prefix of each OTHER service.</summary>
    public static TheoryData<string, string> ServicePairs()
    {
        var services = new Dictionary<string, string[]>
        {
            ["Orders."] = OrdersAssemblies,
            ["Menu."] = MenuAssemblies,
            ["Kitchen."] = KitchenAssemblies,
            ["Notifications."] = NotificationsAssemblies,
        };

        var pairs = new TheoryData<string, string>();
        foreach (var (prefix, assemblies) in services)
        {
            foreach (var assembly in assemblies)
            {
                foreach (var otherPrefix in services.Keys.Where(other => other != prefix))
                {
                    pairs.Add(assembly, otherPrefix);
                }
            }
        }

        return pairs;
    }

    [Theory]
    [MemberData(nameof(ServicePairs))]
    public void Service_DoesNotReferenceAnotherService(string assemblyName, string otherServicePrefix)
    {
        References(assemblyName).Should().NotContain(
            name => name.StartsWith(otherServicePrefix, StringComparison.Ordinal),
            "services only talk through integration events (Comandas.Contracts), never through each other's code");
    }

    [Theory]
    [InlineData("Orders.")]
    [InlineData("Menu.")]
    [InlineData("Kitchen.")]
    [InlineData("Comandas.SharedKernel")] // not even the domain basics or the Contracts: it forwards HTTP, it does not understand it
    [InlineData("Comandas.Contracts")]
    public void Gateway_DoesNotReferenceAnyServiceCode(string prefix)
    {
        // Comandas.ServiceDefaults (hosting plumbing, step 4.11) is the one shared project it may use.
        References("Comandas.Gateway").Should().NotContain(
            name => name.StartsWith(prefix, StringComparison.Ordinal),
            "the gateway knows the services only by their network address (configuration)");
    }

    [Theory]
    [InlineData("Comandas.ServiceDefaults")]
    [InlineData("Comandas.ServiceDefaults.SqlServer")]
    public void ServiceDefaults_KnowsNothingAboutTheBusiness(string assemblyName)
    {
        // Shared by every executable, so it must stay technical: sharing business code here would couple the services.
        References(assemblyName).Should().NotContain(
            name => (name.StartsWith("Comandas.", StringComparison.Ordinal) && !name.StartsWith("Comandas.ServiceDefaults", StringComparison.Ordinal))
                || name.StartsWith("Orders.", StringComparison.Ordinal)
                || name.StartsWith("Menu.", StringComparison.Ordinal)
                || name.StartsWith("Kitchen.", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Orders.Domain")]
    [InlineData("Orders.Application")]
    [InlineData("Orders.Infrastructure")]
    [InlineData("Menu.Domain")]
    [InlineData("Menu.Application")]
    [InlineData("Menu.Infrastructure")]
    [InlineData("Kitchen.Domain")]
    [InlineData("Kitchen.Application")]
    [InlineData("Kitchen.Infrastructure")]
    public void OnlyTheApi_UsesTheHostingDefaults(string assemblyName)
    {
        // Hosting (logging, health, startup migration) is composed in the API, the composition root (step 4.13).
        References(assemblyName).Should().NotContain(name => name.StartsWith("Comandas.ServiceDefaults", StringComparison.Ordinal));
    }

    [Fact]
    public void MenuDomain_DependsOnlyOnSharedKernel()
    {
        References("Menu.Domain").Where(name => !name.StartsWith("System", StringComparison.Ordinal))
            .Should().BeEquivalentTo(["Comandas.SharedKernel"], "business rules must not depend on frameworks");
    }

    [Fact]
    public void MenuApplication_DoesNotReferenceInfrastructureOrPersistence()
    {
        References("Menu.Application").Should().NotContain(
            name => name == "Menu.Infrastructure" || name == "Menu.API" || name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
    }

    [Fact]
    public void MenuInfrastructure_DoesNotReferenceTheApi()
    {
        References("Menu.Infrastructure").Should().NotContain("Menu.API");
    }

    private static IEnumerable<string> References(string assemblyName) =>
        Assembly.Load(assemblyName).GetReferencedAssemblies().Select(reference => reference.Name ?? string.Empty);
}
