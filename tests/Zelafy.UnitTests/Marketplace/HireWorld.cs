using Microsoft.Extensions.Options;
using Zelafy.Identity.Application.Contracts;
using Zelafy.Marketplace.Application.Features.CancelHire;
using Zelafy.Marketplace.Application.Features.Checkout;
using Zelafy.Marketplace.Application.Features.HireProfessional;
using Zelafy.Marketplace.Application.Features.Jobs;
using Zelafy.Marketplace.Application.Features.Orders;
using Zelafy.Marketplace.Application.Features.ReconcileHires;
using Zelafy.Marketplace.Application.Features.SimulatePayment;
using Zelafy.Marketplace.Application.Hires;
using Zelafy.Marketplace.Domain.Hires;
using Zelafy.SharedKernel.Payments;
using Zelafy.SharedKernel.Results;
using Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;

namespace Zelafy.UnitTests.Marketplace;

/// <summary>O mundo da proposta, com o cliente pronto para contratar: a taxa é de 10% e o provedor, o de mentira.</summary>
internal sealed class HireWorld
{
    /// <summary>Um CPF inventado que passa na conta dos dígitos.</summary>
    public const string Cpf = "529.982.247-25";

    public const string DeclinedCard = "simulated-declined";

    public HireWorld()
    {
        Offers.Directory.Cards[ProposalWorld.Rafael] = new UserCard(ProposalWorld.Rafael, "Rafael Pereira", "Rafael P.", "(47) 9****-0102", null);
        Contacts.Phones[OrderWorld.Client] = "+5547900000101";
        Contacts.Phones[ProposalWorld.Rafael] = "+5547900000102";
    }

    public ProposalWorld Offers { get; } = new();

    public OrderWorld Orders => Offers.Orders;

    public InMemoryHires Hires => Orders.Hires;

    public GatewayStub Gateway => Orders.Gateway;

    public FakeContacts Contacts => Orders.Contacts;

    public MovableClock Clock => Orders.Clock;

    public IPaymentGateway? OtherGateway { get; set; }

    public async Task<(Guid Order, Guid Proposal)> AnOffer(Func<ProposalInputOf, ProposalInputOf>? change = null)
    {
        var order = await Offers.AnOrder(input => input with { Timing = "flexible" });
        var input = ProposalWorld.AProposal();
        var changed = (change ?? (same => same))(new ProposalInputOf(input.Date!.Value, input.Period!));
        return (order, (await Offers.Send(order, input with { Date = changed.Date, Period = changed.Period })).Value.Id);
    }

    public static HireInput Pix(Guid proposal, Guid? id = null) => new(id ?? Guid.NewGuid(), proposal, "pix", Cpf, "marina@exemplo.com", null);

    public static HireInput Card(Guid proposal, string token = "tok_teste", Guid? id = null) => Pix(proposal, id) with { Method = "card", CardToken = token };

    public Task<Result<Guid>> Start(Guid order, HireInput input, Guid? client = null)
        => new StartHireHandler(Orders.Orders, Orders.Proposals, Hires, Orders.Settlement, Gateway, Options.Create(Offers.Hiring), Clock)
            .Handle(new StartHireCommand(client ?? OrderWorld.Client, order, input), default);

    public Task<Result<HireView>> Charge(Guid order, Guid hire, HireInput input, Guid? client = null)
        => new ChargeHireHandler(Orders.Orders, Hires, Orders.Settlement, Orders.Reader, Gateway, Clock)
            .Handle(new ChargeHireCommand(client ?? OrderWorld.Client, order, hire, input), default);

    /// <summary>Os dois passos seguidos, como o endpoint faz.</summary>
    public async Task<Result<HireView>> Hire(Guid order, HireInput input)
    {
        var started = await Start(order, input);
        return started.IsSuccess ? await Charge(order, started.Value, input) : Result.Failure<HireView>(started.Error);
    }

    /// <summary>Um pedido já contratado e pago no cartão.</summary>
    public async Task<(Guid Order, Guid Proposal, Guid Hire)> AHiredOrder(Func<ProposalInputOf, ProposalInputOf>? change = null)
    {
        var (order, proposal) = await AnOffer(change);
        return (order, proposal, (await Hire(order, Card(proposal))).Value.Id);
    }

    public Task<Result> CancelByClient(Guid order, Guid? client = null)
        => new CancelHireHandler(Orders.Orders, Hires, Orders.Discards, Orders.Notices, Clock)
            .Handle(new CancelHireCommand(client ?? OrderWorld.Client, order), default);

    public Task<Result> Leave(Guid hire, Guid? professional = null)
        => new LeaveJobHandler(Orders.Orders, Orders.Proposals, Hires, Orders.Notices, Clock)
            .Handle(new LeaveJobCommand(professional ?? ProposalWorld.Rafael, hire), default);

    public Task<Result> Reconcile(Guid hire)
        => new ReconcileHireHandler(
                Orders.Orders, Orders.Proposals, Hires, Orders.Settlement, Gateway, Clock, new RecordingLogger<ReconcileHireHandler>(Orders.Sink))
            .Handle(new ReconcileHireCommand(hire), default);

    public Task<Result<HireView>> Simulate(Guid order, bool paid, Guid? client = null)
        => new SimulatePaymentHandler(Orders.Orders, Hires, Orders.Settlement, Orders.Reader, OtherGateway ?? Gateway, Clock)
            .Handle(new SimulatePaymentCommand(client ?? OrderWorld.Client, order, paid), default);

    public Task<Result<CheckoutView>> Checkout(Guid order, Guid proposal, Guid? client = null)
        => new GetCheckoutHandler(Orders.Orders, Orders.Proposals, Offers.Directory, Gateway, Options.Create(Offers.Hiring), Clock)
            .Handle(new GetCheckoutQuery(client ?? OrderWorld.Client, order, proposal), default);

    public async Task<IReadOnlyList<JobSummaryView>> Jobs(Guid? professional = null)
        => (await new ListJobsHandler(Hires).Handle(new ListJobsQuery(professional ?? ProposalWorld.Rafael), default)).Value;

    public Task<Result<JobView>> Job(Guid hire, Guid? professional = null)
        => new GetJobHandler(Hires, Orders.Proposals, Orders.Orders, Offers.Directory, Contacts)
            .Handle(new GetJobQuery(professional ?? ProposalWorld.Rafael, hire), default);

    public Task<Result<OrderPhotoContent>> JobPhoto(Guid hire, Guid? professional = null)
        => new GetJobPhotoHandler(Hires, Orders.Orders, Orders.Storage, new RecordingLogger<GetJobPhotoHandler>(Orders.Sink))
            .Handle(new GetJobPhotoQuery(professional ?? ProposalWorld.Rafael, hire, 1), default);

    public Hire Saved(Guid id) => Hires.Items.Single(hire => hire.Id == id);
}

/// <summary>O que um teste de contratação muda na proposta.</summary>
internal sealed record ProposalInputOf(DateOnly Date, string Period);
