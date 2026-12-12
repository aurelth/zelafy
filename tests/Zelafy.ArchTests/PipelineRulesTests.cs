using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.ArchTests;

public class PipelineRulesTests
{
    private static readonly Type[] Behaviors =
    [
        .. typeof(Result).Assembly.GetTypes().Where(type => type.IsClass && type.Name.EndsWith("Behavior`2", StringComparison.Ordinal)),
    ];

    [Fact]
    public void Behaviors_AreNotPublic()
    {
        // Quem usa o pipeline o conhece pelo AddCqrs; os comportamentos são detalhe do SharedKernel.
        Behaviors.Should().HaveCount(3, "a regra não pode passar no vazio");
        Behaviors.Should().OnlyContain(type => !type.IsPublic);
    }

    [Fact]
    public void TransactionBehavior_OnlyAppliesToCommands()
    {
        // Sem esta restrição o contêiner de DI passaria a abrir transação também para consultas.
        var transaction = Behaviors.Single(type => type.Name == "TransactionBehavior`2");

        var request = transaction.GetGenericArguments()[0];

        request.GetGenericParameterConstraints().Should().Contain(typeof(IBaseCommand));
    }

    [Fact]
    public void EveryCommandContract_CarriesTheCommandMarker()
    {
        typeof(ICommand).GetInterfaces().Should().Contain(typeof(IBaseCommand));
        typeof(ICommand<>).GetInterfaces().Should().Contain(typeof(IBaseCommand));
    }

    [Fact]
    public void QueryContracts_DoNotCarryTheCommandMarker()
    {
        typeof(IQuery<>).GetInterfaces().Should().NotContain(typeof(IBaseCommand));
    }
}
