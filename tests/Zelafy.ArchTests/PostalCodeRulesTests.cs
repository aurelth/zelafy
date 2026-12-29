using Zelafy.PostalCodes;
using Zelafy.SharedKernel.PostalCodes;

namespace Zelafy.ArchTests;

public class PostalCodeRulesTests
{
    private const string PostalCodesNamespace = "Zelafy.PostalCodes";

    private static readonly System.Reflection.Assembly PostalCodes = typeof(PostalCodeServiceCollectionExtensions).Assembly;

    [Fact]
    public void TheAdapter_KnowsNoModuleNorTheApi_AndShowsOnlyItsRegistration()
    {
        Types.InAssembly(PostalCodes)
            .ShouldNot().HaveDependencyOnAny("Zelafy.Identity", "Zelafy.Marketplace", "Zelafy.Persistence", "Zelafy.Storage", "Zelafy.Payments", "Zelafy.Api")
            .GetResult()
            .ShouldBeSatisfied();
        Types.InAssembly(PostalCodes).That().ArePublic().GetTypes().Select(type => type.Name)
            .Should().BeEquivalentTo([nameof(PostalCodeServiceCollectionExtensions)]);
    }

    [Fact]
    public void OnlyTheAdapter_ImplementsTheContract_AndNoModuleKnowsIt()
    {
        Types.InAssemblies(Architecture.Assemblies).That().ImplementInterface(typeof(IPostalCodeDirectory)).GetTypes()
            .Should().ContainSingle().Which.Namespace.Should().Be(PostalCodesNamespace);

        var modules = Architecture.Assemblies.Where(assembly =>
            assembly.GetName().Name!.StartsWith("Zelafy.Identity", StringComparison.Ordinal)
            || assembly.GetName().Name!.StartsWith("Zelafy.Marketplace", StringComparison.Ordinal)).ToArray();
        modules.Should().HaveCount(6, "a regra não pode passar no vazio");
        Types.InAssemblies(modules).ShouldNot().HaveDependencyOn(PostalCodesNamespace).GetResult().ShouldBeSatisfied();
    }
}
