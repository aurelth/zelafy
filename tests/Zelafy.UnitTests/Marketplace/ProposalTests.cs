using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.Marketplace.Domain.Proposals;
using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.Marketplace;

/// <summary>As regras que não dependem de ninguém: o que uma proposta aceita, até quando vale, e o que é contato.</summary>
public class ProposalTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 19, 0, 0, TimeSpan.Zero);

    private static readonly OrderSchedule Day = OrderSchedule.Create(OrderTiming.OnDate, new DateOnly(2027, 1, 5), DayPeriod.Morning, Now)!;

    private static Result<Proposal> Submit(int? price = 21_000, bool? material = false, string? details = "Troca e teste do chuveiro.", OrderSchedule? day = null)
        => Proposal.Submit(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), price, material, details, day ?? Day, Now);

    [Theory]
    [InlineData(null, false)]
    [InlineData(-1, false)]
    [InlineData(999, false)]
    [InlineData(1_000, true)]
    [InlineData(99_999_999, true)]
    [InlineData(100_000_000, false)]
    public void ThePrice_GoesFromTenReaisToWhatTheFieldHolds(int? cents, bool accepted)
    {
        var proposal = Submit(price: cents);

        proposal.IsSuccess.Should().Be(accepted);
        if (!accepted)
        {
            proposal.Error.Should().Be(MarketplaceErrors.InvalidProposalPrice);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  curta   ")]
    [InlineData("a\u0007bcdefghijkl")]
    public void TheDetails_NeedTenLetters_OfPlainText(string? details)
        => Submit(details: details).Error.Should().Be(MarketplaceErrors.InvalidProposalDetails);

    [Fact]
    public void TheDetails_StopAtFiveHundred_AndTheMaterialAndTheDayAreRequired()
    {
        Submit(details: new string('a', 500)).IsSuccess.Should().BeTrue();
        Submit(details: new string('a', 501)).Error.Should().Be(MarketplaceErrors.InvalidProposalDetails);
        Submit(material: null).Error.Should().Be(MarketplaceErrors.InvalidProposalMaterial);
        Submit(details: "Me chama no 47 90000-0000.").Error.Should().Be(MarketplaceErrors.ProposalHasContact);
        Submit(day: OrderSchedule.Create(OrderTiming.Soon, null, null, Now)).Error.Should().Be(MarketplaceErrors.InvalidProposalSchedule);
        Proposal.Submit(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 2_000, true, "Troca e teste.", null, Now).Error
            .Should().Be(MarketplaceErrors.InvalidProposalSchedule);
    }

    [Fact]
    public void AProposal_NeedsAnOrderAndAProfessional()
    {
        foreach (var (id, order, professional) in new[]
        {
            (Guid.Empty, Guid.NewGuid(), Guid.NewGuid()),
            (Guid.NewGuid(), Guid.Empty, Guid.NewGuid()),
            (Guid.NewGuid(), Guid.NewGuid(), Guid.Empty),
        })
        {
            var act = () => Proposal.Submit(id, order, professional, 2_000, true, "Troca e teste.", Day, Now);
            act.Should().Throw<ArgumentException>();
        }
    }

    [Fact]
    public void AProposal_IsOfferedUntilTheEndOfItsDayInBrasilia_OrUntilWithdrawn()
    {
        var proposal = Submit().Value;
        var lastMinute = new DateTimeOffset(2027, 1, 6, 2, 59, 0, TimeSpan.Zero);

        (proposal.IsOffered(lastMinute), proposal.IsPast(lastMinute)).Should().Be((true, false));
        (proposal.IsOffered(lastMinute.AddMinutes(1)), proposal.IsPast(lastMinute.AddMinutes(1))).Should().Be((false, true));

        proposal.Withdraw(Now.AddHours(1)).Should().BeTrue();
        proposal.Withdraw(Now.AddHours(2)).Should().BeFalse();
        proposal.WithdrawnAt.Should().Be(Now.AddHours(1));
        proposal.IsOffered(Now).Should().BeFalse();
    }

    [Theory]
    [InlineData("47 90000-0000")]
    [InlineData("(47) 90000-0000")]
    [InlineData("+55 47 9 0000 0000")]
    [InlineData("47900000000")]
    [InlineData("3322-1100")]
    [InlineData("liga 047.3322.1100 hoje")]
    [InlineData("rafael@exemplo.com.br")]
    [InlineData("segue no insta @rafaeleletrica")]
    [InlineData("https://exemplo.test")]
    [InlineData("WWW.exemplo.test")]
    [InlineData("rafaeleletrica.com.br")]
    [InlineData("wa.me/55")]
    public void AContact_IsFound(string text) => ContactDetails.AreIn($"Faço hoje. {text} obrigado").Should().BeTrue();

    [Theory]
    [InlineData("Split de 12000 BTUs e outro de 18000 BTUs")]
    [InlineData("São 12000 18000 e 24000")]
    [InlineData("Das 09:00 às 17:00, no dia 05/01/2027 ou 06.01.2027")]
    [InlineData("O CEP é 89010-100, número 1200")]
    [InlineData("Custa R$ 1.500,00 em 10 vezes de R$ 150,00")]
    [InlineData("Fio de 2,5 mm. Comprimento 1200 x 600 mm")]
    [InlineData("Limpo o local. Comigo não tem sujeira")]
    [InlineData("Tomada 220 V, disjuntor de 40 A")]
    public void AMeasureADateOrAPrice_IsNotAContact(string text) => ContactDetails.AreIn(text).Should().BeFalse();
}
