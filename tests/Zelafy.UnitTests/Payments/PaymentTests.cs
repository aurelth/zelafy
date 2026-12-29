using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Zelafy.Payments;
using Zelafy.SharedKernel.Payments;

namespace Zelafy.UnitTests.Payments;

/// <summary>O provedor de mentira, e quem pode ligá-lo.</summary>
public class PaymentTests
{
    private readonly SimulatedPaymentGateway _gateway = new();

    private static PaymentCharge ACharge(PaymentMethod method, string? token = null)
        => new(Guid.NewGuid(), 21_000, method, "Zelafy", new Payer("52998224725", "marina@exemplo.com"), token, DateTimeOffset.UnixEpoch);

    [Fact]
    public async Task ACard_IsApproved_UnlessItIsTheOneThatFails()
    {
        (await _gateway.Charge(ACharge(PaymentMethod.Card, "tok"), default)).Should().Be(new PaymentState(PaymentStatus.Approved));
        (await _gateway.Charge(ACharge(PaymentMethod.Card, SimulatedPaymentGateway.DeclinedCard), default)).Status.Should().Be(PaymentStatus.Declined);
    }

    [Fact]
    public async Task APix_WaitsForWhoTests_AndSaysItIsFake()
    {
        var charge = ACharge(PaymentMethod.Pix);
        var first = await _gateway.Charge(charge, default);
        first.Status.Should().Be(PaymentStatus.Pending);
        first.PixCode.Should().StartWith("PIX-DE-TESTE-NAO-PAGUE-");
        (await _gateway.Charge(charge, default)).Should().Be(first, "repetir não cobra de novo");

        _gateway.Approve(charge.Reference);

        (await _gateway.Find(charge.Reference, default)).Status.Should().Be(PaymentStatus.Approved);
        (await _gateway.Cancel(charge.Reference, default)).Status.Should().Be(PaymentStatus.Approved, "o que foi pago não se cancela: devolve-se");
        (await _gateway.Refund(charge.Reference, default)).Should().BeTrue();
    }

    [Fact]
    public async Task ACancelledCharge_CannotBePaid_NotEvenIfItComesLate()
    {
        var charge = ACharge(PaymentMethod.Pix);
        await _gateway.Charge(charge, default);
        (await _gateway.Cancel(charge.Reference, default)).Status.Should().Be(PaymentStatus.Cancelled);
        _gateway.Approve(charge.Reference);
        (await _gateway.Find(charge.Reference, default)).Status.Should().Be(PaymentStatus.Cancelled);

        var late = ACharge(PaymentMethod.Card, "tok");
        await _gateway.Cancel(late.Reference, default);
        (await _gateway.Charge(late, default)).Status.Should().Be(PaymentStatus.Cancelled);

        _gateway.Approve(Guid.NewGuid());
        (await _gateway.Find(Guid.NewGuid(), default)).Status.Should().Be(PaymentStatus.Cancelled, "depois de um reinício ninguém conhece a cobrança");
    }

    [Theory]
    [InlineData("", "Production", true)]
    [InlineData("Simulated", "Development", true)]
    [InlineData("simulated", "Dev", true)]
    [InlineData("Simulated", "Testing", true)]
    [InlineData("Simulated", "Staging", false)]
    [InlineData("Simulated", "Production", false)]
    [InlineData("Simulated", "Producao", false)]
    [InlineData("Outro", "Development", false)]
    public void TheFakeProvider_OnlyWorksWhereNobodyPaysForReal(string provider, string environment, bool accepted)
    {
        var act = () => Provider(provider, environment).GetRequiredService<IOptions<PaymentOptions>>().Value;

        if (accepted)
        {
            act().Provider.Should().Be(provider);
        }
        else
        {
            act.Should().Throw<OptionsValidationException>().WithMessage("Payments:Provider*");
        }
    }

    [Fact]
    public async Task TheRegistration_PicksOneProviderForTheWholeProcess()
    {
        var simulated = Provider("Simulated", "Development");
        simulated.GetRequiredService<IPaymentGateway>().Should().BeOfType<SimulatedPaymentGateway>()
            .And.BeSameAs(simulated.GetRequiredService<IPaymentGateway>());

        var none = Provider("", "Production").GetRequiredService<IPaymentGateway>();
        (none.IsAvailable, none.IsSimulated).Should().Be((false, false));
        foreach (var call in new Func<Task>[]
        {
            () => none.Charge(ACharge(PaymentMethod.Pix), default), () => none.Find(Guid.Empty, default),
            () => none.Cancel(Guid.Empty, default), () => none.Refund(Guid.Empty, default),
        })
        {
            await call.Should().ThrowAsync<InvalidOperationException>().WithMessage("*Payments:Provider*");
        }
    }

    private static ServiceProvider Provider(string provider, string environment)
        => new ServiceCollection()
            .AddSingleton<IHostEnvironment>(new FakeHostEnvironment(environment))
            .AddPayments(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Payments:Provider"] = provider }).Build())
            .BuildServiceProvider();
}
