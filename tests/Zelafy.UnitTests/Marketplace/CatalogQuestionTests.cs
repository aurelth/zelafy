using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Catalog;
using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.Marketplace;

public class CatalogQuestionTests
{
    private static QuestionDraft Choice(string? text = "Qual é o tipo?", params string?[] options)
        => new(null, text, QuestionKind.One, true, options.Length == 0 ? ["Split", "Janela"] : options);

    private static Result<IReadOnlyList<CatalogQuestion>> Build(params QuestionDraft?[] drafts)
        => CatalogQuestion.BuildList("cleaning-home", drafts, []);

    [Fact]
    public void TheList_KeepsTheOrder_AndNormalizesTheTexts()
    {
        var built = Build(
            Choice("  Qual é   o tipo? ", " Split ", "Janela"),
            new QuestionDraft(null, "Quantos aparelhos?", QuestionKind.Number, false, null)).Value;

        built.Select(question => question.Position).Should().Equal(1, 2);
        built[0].Text.Should().Be("Qual é o tipo?");
        built[0].Options.Should().Equal("Split", "Janela");
        built[0].IsRequired.Should().BeTrue();
        built[0].ServiceCode.Should().Be("cleaning-home");
        built[1].Kind.Should().Be(QuestionKind.Number);
        built[1].IsRequired.Should().BeFalse();
        built[1].Options.Should().BeEmpty();
        built.Select(question => question.Id).Should().OnlyHaveUniqueItems().And.NotContain(Guid.Empty);
    }

    [Fact]
    public void AQuestionThatExisted_KeepsItsId_AndAnUnknownOrRepeatedIdBecomesANewQuestion()
    {
        var current = Build(Choice("Primeira?"), Choice("Segunda?")).Value;
        var stranger = Guid.NewGuid();

        var built = CatalogQuestion.BuildList(
            "cleaning-home",
            [
                Choice("Segunda, editada?") with { Id = current[1].Id },
                Choice("Cópia?") with { Id = current[1].Id },
                Choice("De outra lista?") with { Id = stranger },
            ],
            current).Value;

        built[0].Id.Should().Be(current[1].Id);
        built[1].Id.Should().NotBe(current[1].Id);
        built[2].Id.Should().NotBe(stranger);
    }

    [Theory]
    [InlineData(QuestionKind.Number)]
    [InlineData(QuestionKind.Text)]
    public void OutsideTheChoices_TheOptionsAreIgnored(QuestionKind kind)
    {
        Build(new QuestionDraft(null, "Quantos?", kind, true, ["", null, "x"])).Value.Single().Options.Should().BeEmpty();
    }

    public static TheoryData<string?, string?[]> Bad => new()
    {
        { "", ["a", "b"] },
        { null, ["a", "b"] },
        { "??", ["a", "b"] },
        { "Duas\nlinhas?", ["a", "b"] },
        { new string('a', 121), ["a", "b"] },
        { "Uma opção só?", ["a"] },
        { "Opção vazia?", ["a", "b", " "] },
        { "Opção nula?", ["a", "b", null] },
        { "Opção repetida?", ["Sim", "sim"] },
        { "Opção comprida?", ["a", new string('b', 41)] },
        { "Opções demais?", ["1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "12", "13"] },
    };

    [Theory]
    [MemberData(nameof(Bad))]
    public void OneBadQuestion_RefusesTheWholeList(string? text, string?[] options)
    {
        Build(Choice(), Choice(text, options)).Error.Should().Be(MarketplaceErrors.InvalidQuestions);
    }

    [Fact]
    public void AMissingQuestion_OrMoreThanTheLimit_IsRefused_AndTheLimitItselfIsNot()
    {
        Build(null, Choice()).Error.Should().Be(MarketplaceErrors.InvalidQuestions);
        Build([.. Enumerable.Repeat(Choice(), 11)]).Error.Should().Be(MarketplaceErrors.InvalidQuestions);
        Build([.. Enumerable.Repeat(Choice(), 10)]).Value.Should().HaveCount(10);
        Build().Value.Should().BeEmpty("um serviço pode ficar só com as perguntas de todos");
        Build(new QuestionDraft(null, new string('a', 120), QuestionKind.Many, true, [.. Enumerable.Range(1, 12).Select(n => $"{n}")]))
            .IsSuccess.Should().BeTrue();
    }
}
