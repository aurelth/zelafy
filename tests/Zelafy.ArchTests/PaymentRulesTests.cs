using Zelafy.Payments;
using Zelafy.SharedKernel.Payments;

namespace Zelafy.ArchTests;

public class PaymentRulesTests
{
    private const string PaymentsNamespace = "Zelafy.Payments";

    private static readonly System.Reflection.Assembly Payments = typeof(PaymentServiceCollectionExtensions).Assembly;

    [Fact]
    public void TheAdapter_KnowsNoModuleNorTheApi_AndShowsOnlyItsRegistration()
    {
        Types.InAssembly(Payments)
            .ShouldNot().HaveDependencyOnAny("Zelafy.Identity", "Zelafy.Marketplace", "Zelafy.Persistence", "Zelafy.Storage", "Zelafy.PostalCodes", "Zelafy.Api")
            .GetResult()
            .ShouldBeSatisfied();
        Types.InAssembly(Payments).That().ArePublic().GetTypes().Select(type => type.Name)
            .Should().BeEquivalentTo([nameof(PaymentServiceCollectionExtensions)]);
    }

    [Fact]
    public void OnlyTheAdapter_TalksToAProvider_AndOnlyTheRegistrationKnowsTheAdapter()
    {
        Types.InAssemblies(Architecture.Assemblies).That().ImplementInterface(typeof(IPaymentGateway)).GetTypes()
            .Should().NotBeEmpty().And.OnlyContain(type => type.Namespace == PaymentsNamespace);
        Types.InAssemblies([.. Architecture.Assemblies.Except([Payments, typeof(Program).Assembly])])
            .ShouldNot().HaveDependencyOn(PaymentsNamespace)
            .GetResult()
            .ShouldBeSatisfied();
    }
}
