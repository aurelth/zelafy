using Zelafy.Marketplace.Domain.Catalog;
using Zelafy.Marketplace.Domain.Orders;

namespace Zelafy.UnitTests.Marketplace;

/// <summary>As regras de cada parte do pedido: quando, onde e as respostas.</summary>
public class OrderRulesTests
{
    // 01h30 do dia 29 em UTC ainda é dia 28 em Brasília.
    private static readonly DateTimeOffset LateEvening = new(2026, 12, 29, 1, 30, 0, TimeSpan.Zero);
    private static readonly PlaceOfPostalCode Street = new("89010100", "Rua de Teste", "Centro", "Blumenau", "SC", 4202404);
    private static readonly PlaceOfPostalCode City = new("88220000", null, null, "Itapema", "SC", 4208302);

    [Theory]
    [InlineData("2026-12-27", false)]
    [InlineData("2026-12-28", true)]
    [InlineData("2027-03-28", true)]
    [InlineData("2027-03-29", false)]
    public void AChosenDay_GoesFromTodayInBrasilia_ToNinetyDaysAhead(string day, bool accepted)
    {
        var schedule = OrderSchedule.Create(OrderTiming.OnDate, DateOnly.Parse(day, System.Globalization.CultureInfo.InvariantCulture), DayPeriod.Morning, LateEvening);

        (schedule is not null).Should().Be(accepted);
    }

    [Fact]
    public void AChosenDay_NeedsTheDayAndThePeriod_AndTheOtherChoicesIgnoreBoth()
    {
        var day = new DateOnly(2027, 1, 5);

        OrderSchedule.Create(OrderTiming.OnDate, null, DayPeriod.Any, LateEvening).Should().BeNull();
        OrderSchedule.Create(OrderTiming.OnDate, day, null, LateEvening).Should().BeNull();
        OrderSchedule.Create(OrderTiming.OnDate, day, (DayPeriod)9, LateEvening).Should().BeNull();
        OrderSchedule.Create((OrderTiming)9, day, DayPeriod.Any, LateEvening).Should().BeNull();
        foreach (var timing in new[] { OrderTiming.Soon, OrderTiming.Flexible })
        {
            var schedule = OrderSchedule.Create(timing, new DateOnly(2020, 1, 1), DayPeriod.Any, LateEvening)!;
            (schedule.Timing, schedule.Date, schedule.Period).Should().Be((timing, null, null));
        }
    }

    [Fact]
    public void TheStreetOfThePostalCode_WinsOverTheTypedOne()
    {
        var address = OrderAddress.Create(Street, "Rua Inventada", "Outro", " 120  A ", "  ")!;

        (address.Street, address.Neighborhood, address.Number, address.Complement).Should().Be(("Rua de Teste", "Centro", "120 A", ""));
    }

    [Fact]
    public void APostalCodeOfAWholeCity_NeedsTheTypedStreetAndNeighborhood()
    {
        OrderAddress.Create(City, "Rua 240", "Meia Praia", "S/N", null)!.Street.Should().Be("Rua 240");
        OrderAddress.Create(City, null, "Meia Praia", "1", null).Should().BeNull();
        OrderAddress.Create(City, "Rua 240", " ", "1", null).Should().BeNull();
        OrderAddress.Create(City with { Street = "Rua 240" }, null, null, "1", null).Should().BeNull("o CEP disse a rua, mas não o bairro");
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("  ", null)]
    [InlineData("12345678901", null)]
    [InlineData("1\n2", null)]
    [InlineData("1", "Bloco\nB")]
    [InlineData("1", "1234567890123456789012345678901234567890123456789012345678901")]
    public void ANumberOrAComplementThatDoesNotFit_IsRefused(string? number, string? complement)
        => OrderAddress.Create(Street, null, null, number, complement).Should().BeNull();

    private static CatalogQuestion Question(QuestionKind kind, bool required = true, params string[] options)
        => CatalogQuestion.BuildList("x", [new QuestionDraft(null, "Pergunta?", kind, required, options)], []).Value[0];

    private static IReadOnlyList<string>? Answer(CatalogQuestion question, params string[] values)
        => OrderAnswer.Check([question], new Dictionary<Guid, IReadOnlyList<string>> { [question.Id] = values })?.SingleOrDefault()?.Values;

    [Fact]
    public void OneChoice_IsExactlyOneOfTheOptions()
    {
        var question = Question(QuestionKind.One, true, "Sim", "Não");

        Answer(question, "Sim").Should().Equal("Sim");
        Answer(question, "Sim", "Não").Should().BeNull();
        Answer(question, "Talvez").Should().BeNull();
        Answer(question, "sim").Should().BeNull("a tela manda a opção como ela é");
    }

    [Fact]
    public void ManyChoices_ComeInTheOrderOfTheQuestion_WithoutRepeating()
    {
        var question = Question(QuestionKind.Many, true, "Porta", "Janela", "Piso");

        Answer(question, "Piso", "Porta", "Piso").Should().Equal("Porta", "Piso");
        Answer(question, "Piso", "Teto").Should().BeNull();
    }

    [Theory]
    [InlineData("1", "1")]
    [InlineData("007", "7")]
    [InlineData("99999", "99999")]
    [InlineData("0", null)]
    [InlineData("100000", null)]
    [InlineData("-1", null)]
    [InlineData("1,5", null)]
    [InlineData("dois", null)]
    public void ANumber_IsAWholeOneFromOneToTheLimit(string typed, string? kept)
        => Answer(Question(QuestionKind.Number), typed).Should().BeEquivalentTo(kept is null ? null : new[] { kept });

    [Fact]
    public void AShortText_IsOneTidyLine()
    {
        Answer(Question(QuestionKind.Text), "  marca   X ").Should().Equal("marca X");
        Answer(Question(QuestionKind.Text), "duas\nlinhas").Should().BeNull();
        Answer(Question(QuestionKind.Text), new string('a', OrderAnswer.MaxTextLength + 1)).Should().BeNull();
    }

    [Fact]
    public void ARequiredQuestion_CannotBeLeftOut_AndAnOptionalOneCan()
    {
        var none = new Dictionary<Guid, IReadOnlyList<string>>();
        var optional = Question(QuestionKind.Text, required: false);

        OrderAnswer.Check([Question(QuestionKind.Text)], none).Should().BeNull();
        OrderAnswer.Check([optional], none).Should().BeEmpty();
        OrderAnswer.Check([optional], new Dictionary<Guid, IReadOnlyList<string>> { [optional.Id] = [" "] }).Should().BeEmpty();
    }

    [Fact]
    public void AnAnswerToAQuestionThatIsNoLongerAsked_IsIgnored()
        => OrderAnswer.Check([], new Dictionary<Guid, IReadOnlyList<string>> { [Guid.NewGuid()] = ["x"] }).Should().BeEmpty();

    [Theory]
    [InlineData(16, 16, true)]
    [InlineData(4096, 100, true)]
    [InlineData(15, 200, false)]
    [InlineData(200, 4097, false)]
    public void APhoto_CanBeOfAnyShape_WithinTheLimits(int width, int height, bool accepted)
        => (OrderPhoto.Clean(OrderWorld.Photo(width, height)) is not null).Should().Be(accepted);
}
