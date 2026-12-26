using Zelafy.SharedKernel.Storage;
using Zelafy.Storage;

namespace Zelafy.ArchTests;

public class StorageRulesTests
{
    private static readonly System.Reflection.Assembly Storage = typeof(StorageServiceCollectionExtensions).Assembly;

    // O nome inteiro da raiz: "Zelafy.Storage" sozinho também casaria com um "Zelafy.StorageAlgumaCoisa".
    private const string StorageNamespace = "Zelafy.Storage";

    [Fact]
    public void TheStorage_KnowsNoModuleNorTheApi()
    {
        Types.InAssembly(Storage).GetTypes().Should().NotBeEmpty("a regra não pode passar no vazio");
        Types.InAssembly(Storage)
            .ShouldNot().HaveDependencyOnAny("Zelafy.Identity", "Zelafy.Marketplace", "Zelafy.Persistence", "Zelafy.Api")
            .GetResult()
            .ShouldBeSatisfied();
    }

    [Fact]
    public void OnlyTheStorage_ImplementsTheFileContract_AndNothingOfItIsPublicButTheRegistration()
    {
        var implementations = Types.InAssemblies(Architecture.Assemblies).That().ImplementInterface(typeof(IFileStorage));

        implementations.GetTypes().Should().HaveCount(3, "a memória, o S3 e a falta de configuração");
        implementations.Should().ResideInNamespace(StorageNamespace).And().BeSealed().And().NotBePublic().GetResult().ShouldBeSatisfied();
        Types.InAssembly(Storage).That().ArePublic().GetTypes().Select(type => type.Name)
            .Should().BeEquivalentTo([nameof(StorageServiceCollectionExtensions)]);
    }

    [Fact]
    public void TheModules_KnowTheContractOnly_NeverTheStorageItselfNorTheAwsSdk()
    {
        var modules = Architecture.Assemblies.Where(assembly =>
            assembly.GetName().Name!.StartsWith("Zelafy.Identity", StringComparison.Ordinal)
            || assembly.GetName().Name!.StartsWith("Zelafy.Marketplace", StringComparison.Ordinal)).ToArray();

        modules.Should().HaveCount(6, "a regra não pode passar no vazio");
        Types.InAssemblies(modules).ShouldNot().HaveDependencyOnAny(StorageNamespace, "Amazon").GetResult().ShouldBeSatisfied();
    }
}
