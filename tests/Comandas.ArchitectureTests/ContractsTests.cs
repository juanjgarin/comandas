using Assembly = System.Reflection.Assembly;

namespace Comandas.ArchitectureTests;

/// <summary>
/// Rules for the integration-event contracts: the one project every service shares, so it must stay a plain,
/// dependency-free set of immutable messages.
/// </summary>
public sealed class ContractsTests
{
    private static readonly Assembly ContractsAssembly = Assembly.Load("Comandas.Contracts");

    [Fact]
    public void Contracts_DependOnNothingButTheRuntime()
    {
        var references = ContractsAssembly.GetReferencedAssemblies().Select(reference => reference.Name);

        references.Should().OnlyContain(
            name => name != null && (name == "System.Runtime" || name.StartsWith("System.", StringComparison.Ordinal)),
            "a contract that depends on a service or a framework couples every service to it");
    }

    [Fact]
    public void Contracts_AreSealedRecords()
    {
        var types = ContractsAssembly.GetExportedTypes();

        types.Should().NotBeEmpty();
        types.Should().OnlyContain(
            type => type.IsSealed && type.GetMethod("<Clone>$") != null, // the compiler adds <Clone>$ to records
            "integration events are immutable data with value equality, no behavior");
    }

    [Fact]
    public void Contracts_DoNotEndWithDomainEvent()
    {
        ContractsAssembly.GetExportedTypes().Should().OnlyContain(
            type => !type.Name.EndsWith("DomainEvent", StringComparison.Ordinal),
            "naming rule: domain events end in DomainEvent, integration events do not");
    }
}
