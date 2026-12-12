namespace Zelafy.ArchTests;

internal static class RuleAssertions
{
    public static void ShouldBeSatisfied(this TestResult result)
        => result.IsSuccessful.Should().BeTrue(
            because: $"estes tipos violam a regra: {string.Join(", ", result.FailingTypeNames ?? [])}");

    public static void ShouldBeViolatedBy(this TestResult result, string typeName)
    {
        result.IsSuccessful.Should().BeFalse();
        result.FailingTypeNames.Should().ContainSingle(name => name.EndsWith(typeName, StringComparison.Ordinal));
    }
}
