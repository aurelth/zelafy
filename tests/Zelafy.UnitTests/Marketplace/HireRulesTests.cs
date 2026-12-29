using System.Reflection;
using Zelafy.Marketplace.Application;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Hires;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.Marketplace.Domain.Proposals;
using Zelafy.SharedKernel.Payments;

namespace Zelafy.UnitTests.Marketplace;

/// <summary>As regras da contratação que não dependem de ninguém: a taxa, os prazos, os estados e os dados de quem paga.</summary>
public class HireRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 19, 0, 0, TimeSpan.Zero);

    private static Hire AHire(DayPeriod period = DayPeriod.Morning, PaymentMethod method = PaymentMethod.Pix)
    {
        var proposal = (Proposal)Activator.CreateInstance(
            typeof(Proposal), BindingFlags.Instance | BindingFlags.NonPublic, null, [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Now], null)!;
        Set(proposal, nameof(Proposal.PriceCents), 21_050);
        Set(proposal, nameof(Proposal.Date), new DateOnly(2027, 1, 5));
        Set(proposal, nameof(Proposal.Period), period);
        return Hire.Start(Guid.NewGuid(), proposal, method, 1_000, Now);

        static void Set(Proposal target, string name, object value) => typeof(Proposal).GetProperty(name)!.SetValue(target, value);
    }

    [Theory]
    [InlineData(21_000, 1_000, 2_100)]
    [InlineData(1_005, 1_000, 101)] // 100,5 centavos sobem
    [InlineData(1_004, 1_000, 100)]
    [InlineData(0, 1_000, 0)]
    [InlineData(21_000, 0, 0)]
    [InlineData(100_000_000, 5_000, 50_000_000)]
    public void TheFee_IsAShareOfTheAmount_RoundedToTheCent(int amount, int basisPoints, int fee) => HireFee.Of(amount, basisPoints).Should().Be(fee);

    [Theory]
    [InlineData(-1, 100)]
    [InlineData(100, -1)]
    [InlineData(100, 5_001)]
    public void AnImpossibleFee_IsAMistakeOfTheCode(int amount, int basisPoints)
        => FluentActions.Invoking(() => HireFee.Of(amount, basisPoints)).Should().Throw<ArgumentOutOfRangeException>();

    [Theory]
    [InlineData("529.982.247-25", "52998224725")]
    [InlineData("11144477735", "11144477735")]
    [InlineData(" 111 444 777 35 ", "11144477735")]
    [InlineData("529.982.247-26", null)] // o último dígito não confere
    [InlineData("529.982.247-35", null)] // nem o penúltimo
    [InlineData("111.111.111-11", null)] // passa na conta e não existe
    [InlineData("5299822472", null)]
    [InlineData("529982247255", null)]
    [InlineData("529982247٢5", null)]
    [InlineData("abc", null)]
    [InlineData(null, null)]
    public void ThePayerCpf_HasToAddUp(string? typed, string? digits)
    {
        var payer = PayerData.Create(typed, "marina@exemplo.com");

        if (digits is null)
        {
            payer.Error.Should().Be(MarketplaceErrors.InvalidPayerCpf);
        }
        else
        {
            payer.Value.Cpf.Should().Be(digits);
        }
    }

    [Theory]
    [InlineData(" marina@exemplo.com ", true)]
    [InlineData("marina@exemplo", false)]
    [InlineData("Marina <marina@exemplo.com>", false)]
    [InlineData("marina souza@exemplo.com", false)]
    [InlineData("marina", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void ThePayerEmail_HasToBeOne(string? typed, bool accepted)
    {
        var payer = PayerData.Create(HireWorld.Cpf, typed);

        payer.IsSuccess.Should().Be(accepted);
        (accepted ? payer.Value.Email : payer.Error.Code).Should().Be(accepted ? "marina@exemplo.com" : MarketplaceErrors.InvalidPayerEmail.Code);
    }

    [Fact]
    public void AnEmailTooLong_IsRefused_AndThePayerNeverPrintsItself()
    {
        PayerData.Create(HireWorld.Cpf, new string('a', PayerData.MaxEmailLength) + "@exemplo.com").IsFailure.Should().BeTrue();
        PayerData.Create(HireWorld.Cpf, "marina@exemplo.com").Value.ToString().Should().NotContain("marina").And.NotContain("529");
        HireWorld.Card(Guid.NewGuid()).ToString().Should().Be("HireInput");
        new PaymentCharge(Guid.NewGuid(), 1, PaymentMethod.Card, "x", new Payer("52998224725", "marina@exemplo.com"), "tok_teste", Now)
            .ToString().Should().NotContain("marina").And.NotContain("529").And.NotContain("tok_teste");
    }

    [Theory]
    [InlineData(DayPeriod.Morning, 11)]
    [InlineData(DayPeriod.Any, 11)]
    [InlineData(DayPeriod.Afternoon, 16)]
    public void TheClientUndoesAloneUntilADayBefore_InBrasiliaTime(DayPeriod period, int utcHour)
        => AHire(period).CancellableUntil.Should().Be(new DateTimeOffset(2027, 1, 4, utcHour, 0, 0, TimeSpan.Zero));

    [Fact]
    public void AHire_KeepsTheAmountAndTheFeeOfItsDay_AndWaitsHalfAnHour()
    {
        var hire = AHire();

        (hire.AmountCents, hire.FeeCents, hire.Status, hire.ExpiresAt).Should().Be((21_050, 2_105, HireStatus.AwaitingPayment, Now.AddMinutes(30)));
        hire.IsPayable(Now.AddMinutes(30).AddTicks(-1)).Should().BeTrue();
        hire.IsPayable(Now.AddMinutes(30)).Should().BeFalse();
        hire.NeedsRefund.Should().BeFalse();
    }

    [Fact]
    public void ThePixCode_LeavesWhenItIsOfNoMoreUse()
    {
        foreach (var end in new Action<Hire>[] { hire => hire.Pay(Now), hire => hire.Expire(), hire => hire.Decline() })
        {
            var hire = AHire();
            hire.WaitForPix("codigo");
            hire.PixCode.Should().Be("codigo");

            end(hire);

            hire.PixCode.Should().BeNull();
            hire.IsPayable(Now).Should().BeFalse();
        }
    }

    [Fact]
    public void EachStep_OnlyComesAfterTheRightOne()
    {
        var hire = AHire();
        hire.Invoking(it => it.Cancel(HireParty.Client, Now)).Should().Throw<InvalidOperationException>("ainda não foi paga");
        hire.Invoking(it => it.MarkRefunded(Now)).Should().Throw<InvalidOperationException>();
        hire.Pay(Now);
        hire.PaidAt.Should().Be(Now);
        foreach (var step in new Action<Hire>[] { it => it.Pay(Now), it => it.Decline(), it => it.Expire(), it => it.WaitForPix("x") })
        {
            hire.Invoking(step).Should().Throw<InvalidOperationException>();
        }

        hire.Cancel(HireParty.Professional, Now.AddHours(1));
        (hire.CancelledBy, hire.CancelledAt, hire.NeedsRefund).Should().Be((HireParty.Professional, Now.AddHours(1), true));
        hire.MarkRefunded(Now.AddHours(2));
        (hire.RefundedAt, hire.NeedsRefund).Should().Be((Now.AddHours(2), false));
        hire.Invoking(it => it.MarkRefunded(Now)).Should().Throw<InvalidOperationException>("devolve-se uma vez só");
    }

    [Fact]
    public void AHire_NeedsAnId()
        => FluentActions.Invoking(() => Hire.Start(Guid.Empty, NewProposal(), PaymentMethod.Pix, 0, Now)).Should().Throw<ArgumentException>();

    private static Proposal NewProposal() => (Proposal)Activator.CreateInstance(
        typeof(Proposal), BindingFlags.Instance | BindingFlags.NonPublic, null, [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Now], null)!;

    [Theory]
    [InlineData(null, 30, true)]
    [InlineData(0, 0, true)]
    [InlineData(5_000, 3_600, true)]
    [InlineData(-1, 30, false)]
    [InlineData(5_001, 30, false)]
    [InlineData(1_000, 0.5, false)]
    [InlineData(1_000, 3_601, false)]
    [InlineData(1_000, -5, false)]
    public void TheSettings_AreCheckedWhenTheApiStarts(int? fee, double seconds, bool accepted)
        => new HiringOptionsValidator().Validate(null, new HiringOptions { FeeBasisPoints = fee, PollInterval = TimeSpan.FromSeconds(seconds) })
            .Succeeded.Should().Be(accepted);
}
