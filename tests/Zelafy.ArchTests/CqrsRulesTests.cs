using System.Reflection;
using Zelafy.ArchTests.Fixtures.Compliant;

namespace Zelafy.ArchTests;

public class CqrsRulesTests
{
    private static readonly Assembly[] FixtureAssembly = [typeof(CompliantQueryHandler).Assembly];

    [Fact]
    public void QueryHandlers_InTheSolution_DoNotDependOnTheCommandSide()
    {
        CqrsRules.QueryHandlersDoNotDependOnTheCommandSide(Architecture.Assemblies).ShouldBeSatisfied();
    }

    [Fact]
    public void Rule_AcceptsAQueryHandlerThatOnlyReads()
    {
        const string fixtures = "Zelafy.ArchTests.Fixtures.Compliant";

        CqrsRules.QueryHandlers(FixtureAssembly, fixtures).Should().ContainSingle();
        CqrsRules.QueryHandlersDoNotDependOnTheCommandSide(FixtureAssembly, fixtures).ShouldBeSatisfied();
    }

    [Fact]
    public void Rule_RejectsAQueryHandlerThatDispatchesCommands()
    {
        var result = CqrsRules.QueryHandlersDoNotDependOnTheCommandSide(
            FixtureAssembly,
            "Zelafy.ArchTests.Fixtures.DispatchingCommands");

        result.ShouldBeViolatedBy("DispatchingQueryHandler");
    }

    [Fact]
    public void Rule_RejectsAQueryHandlerThatUsesACommandHandler()
    {
        var result = CqrsRules.QueryHandlersDoNotDependOnTheCommandSide(
            FixtureAssembly,
            "Zelafy.ArchTests.Fixtures.UsingCommandHandlers");

        result.ShouldBeViolatedBy("CommandHandlerQueryHandler");
    }

    [Fact]
    public void Rule_RejectsAQueryHandlerThatOpensATransaction()
    {
        var result = CqrsRules.QueryHandlersDoNotDependOnTheCommandSide(
            FixtureAssembly,
            "Zelafy.ArchTests.Fixtures.UsingAtomicWork");

        result.ShouldBeViolatedBy("AtomicWorkQueryHandler");
    }
}
