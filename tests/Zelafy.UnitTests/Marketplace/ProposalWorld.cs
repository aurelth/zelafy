using Microsoft.Extensions.Options;
using Zelafy.Identity.Application.Contracts;
using Zelafy.Marketplace.Application;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Features.Offers;
using Zelafy.Marketplace.Application.Features.OpenOrders;
using Zelafy.Marketplace.Application.Features.Orders;
using Zelafy.Marketplace.Application.Features.SubmitProposal;
using Zelafy.Marketplace.Application.Features.WithdrawProposal;
using Zelafy.Marketplace.Application.Notices;
using Zelafy.Marketplace.Application.Proposals;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.Marketplace.Domain.Proposals;
using Zelafy.Marketplace.Infrastructure.Cities;
using Zelafy.SharedKernel.Results;
using Zelafy.TestSupport;
using Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;

namespace Zelafy.UnitTests.Marketplace;

/// <summary>As propostas em memória, sobre os mesmos pedidos do outro dublê, com as regras do domínio no lugar do SQL.</summary>
internal sealed class InMemoryProposals(InMemoryOrders orders) : IProposalRepository
{
    public List<Proposal> Items { get; } = [];

    public List<int> Limits { get; } = [];

    public Task<Order?> FindOrder(Guid orderId, CancellationToken cancellationToken)
        => Task.FromResult(orders.Items.SingleOrDefault(order => order.Id == orderId));

    public Task<IReadOnlyList<OpenOrder>> ListOpenOrders(
        Guid professionalId,
        IReadOnlyList<string> services,
        IReadOnlyList<int> cities,
        DateTimeOffset now,
        int limit,
        CancellationToken cancellationToken)
    {
        Limits.Add(limit);
        return Task.FromResult<IReadOnlyList<OpenOrder>>(
            [.. orders.Items
                .Where(order => new ProfessionalReach(professionalId, services, cities).Covers(order) && order.TakesProposals(now))
                .Where(order => Sent(order.Id, professionalId) is null)
                .OrderByDescending(order => order.CreatedAt)
                .Take(limit)
                .Select(order => new OpenOrder(order, orders.Photos.Count(photo => photo.OrderId == order.Id)))]);
    }

    public Task<Proposal?> Find(Guid proposalId, CancellationToken cancellationToken)
        => Task.FromResult(Items.SingleOrDefault(proposal => proposal.Id == proposalId));

    public Task<Proposal?> FindSent(Guid orderId, Guid professionalId, CancellationToken cancellationToken)
        => Task.FromResult(Sent(orderId, professionalId));

    public Task<Proposal?> FindHired(Guid orderId, CancellationToken cancellationToken)
        => Task.FromResult(Items.SingleOrDefault(proposal => proposal.OrderId == orderId && proposal.Status == ProposalStatus.Hired));

    public Task<bool> HadAny(Guid orderId, CancellationToken cancellationToken)
        => Task.FromResult(Items.Any(proposal => proposal.OrderId == orderId));

    public Task<IReadOnlyList<ProposalOfOrder>> ListSent(Guid professionalId, int limit, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<ProposalOfOrder>>(
            [.. Items.Where(proposal => proposal.ProfessionalId == professionalId && proposal.Status == ProposalStatus.Sent)
                .Take(limit)
                .Select(proposal => new ProposalOfOrder(proposal, orders.Items.Single(order => order.Id == proposal.OrderId)))]);

    public Task<IReadOnlyList<Proposal>> ListOffered(IReadOnlyList<Guid> orderIds, DateTimeOffset now, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<Proposal>>([.. Items.Where(proposal => orderIds.Contains(proposal.OrderId) && proposal.IsOffered(now))]);

    public Task Add(Proposal proposal, CancellationToken cancellationToken)
    {
        Items.Add(proposal);
        return Task.CompletedTask;
    }

    public List<Guid> Withdrawn { get; } = [];

    public Task Withdraw(Proposal proposal, CancellationToken cancellationToken)
    {
        Withdrawn.Add(proposal.Id);
        return Task.CompletedTask;
    }

    private Proposal? Sent(Guid orderId, Guid professionalId)
        => Items.SingleOrDefault(proposal
            => proposal.OrderId == orderId && proposal.ProfessionalId == professionalId && proposal.Status == ProposalStatus.Sent);
}

/// <summary>O mundo do pedido com um profissional verificado, Rafael, que faz o Chuveiro em Blumenau.</summary>
internal sealed class ProposalWorld
{
    public static readonly Guid Rafael = Guid.Parse("22222222-2222-3333-4444-555555555555");

    public ProposalWorld()
    {
        Hire(Rafael, "Rafael P.");
        Directory.Cards[OrderWorld.Client] = new UserCard(OrderWorld.Client, "Marina Souza", "Marina S.", "(47) 9****-0101", null);
    }

    public OrderWorld Orders { get; } = new();

    public InMemoryProposals Proposals => Orders.Proposals;

    public InMemoryProfiles Profiles { get; } = new(new CallLog());

    public FakeDirectory Directory => Orders.Directory;

    public HiringOptions Hiring { get; } = new() { FeeBasisPoints = 1_000 };

    public FakeTextMessages Messages { get; } = new();

    public MovableClock Clock => Orders.Clock;

    /// <summary>Um profissional com o cadastro aprovado (ou não), que faz o Chuveiro em Blumenau.</summary>
    public ProfessionalProfile Hire(Guid id, string name, bool approved = true, string service = "electrical-shower", string city = "blumenau-sc", Guid? photo = null)
    {
        var options = new ProfileOptions(
            [new CatalogOption("electrical-shower", true), new CatalogOption("electrical-off", true)],
            [new CatalogOption("blumenau-sc", true), new CatalogOption("itapema-sc", true)]);
        var profile = ProfessionalProfile.Create(id, [service], [city], "Eletricista há 12 anos.", options, Clock.GetUtcNow()).Value;
        if (approved)
        {
            typeof(ProfessionalProfile).GetProperty(nameof(ProfessionalProfile.Status))!.SetValue(profile, VerificationStatus.Approved);
        }

        Profiles.Items.Add(profile);
        Directory.Cards[id] = new UserCard(id, name, name, "(47) 9****-0102", photo);
        return profile;
    }

    /// <summary>Um pedido enviado pela cliente, com uma foto.</summary>
    public async Task<Guid> AnOrder(Func<Zelafy.Marketplace.Application.Features.SubmitOrder.OrderInput, Zelafy.Marketplace.Application.Features.SubmitOrder.OrderInput>? change = null)
    {
        var input = Orders.AnOrder();
        return (await Orders.Submit(change is null ? input : change(input), null, OrderWorld.Photo())).Value.Id;
    }

    /// <summary>Uma proposta que serve, para o teste estragar uma coisa só.</summary>
    public static ProposalInput AProposal(Guid? id = null)
        => new(id ?? Guid.NewGuid(), 21_000, true, "Chuveiro novo, troca e teste.", new DateOnly(2027, 1, 5), "morning");

    public Task<Result<ProposalView>> Send(Guid order, ProposalInput? input = null, Guid? professional = null)
        => new SubmitProposalHandler(Proposals, Orders.Orders, Profiles, Orders.Catalog, Orders.Notices, Clock)
            .Handle(new SubmitProposalCommand(professional ?? Rafael, order, input ?? AProposal()), default);

    public Task<Result> Withdraw(Guid proposal, Guid? professional = null)
        => new WithdrawProposalHandler(Proposals, Orders.Orders, Orders.Hires, Orders.Settlement, Clock)
            .Handle(new WithdrawProposalCommand(professional ?? Rafael, proposal), default);

    public Task<Result<IReadOnlyList<OpenOrderView>>> Panel(Guid? professional = null)
        => new ListOpenOrdersHandler(Proposals, Profiles, Orders.Catalog, Clock).Handle(new ListOpenOrdersQuery(professional ?? Rafael), default);

    public Task<Result<OpenOrderDetailView>> Open(Guid order, Guid? professional = null)
        => new GetOpenOrderHandler(Proposals, Orders.Orders, Profiles, Orders.Catalog, Directory, Options.Create(Hiring), Clock)
            .Handle(new GetOpenOrderQuery(professional ?? Rafael, order), default);

    public Task<Result<OrderPhotoContent>> OpenPhoto(Guid order, int position = 1, Guid? professional = null)
        => new GetOpenOrderPhotoHandler(
                Proposals, Orders.Orders, Profiles, Orders.Catalog, Orders.Storage, Clock, new RecordingLogger<GetOpenOrderPhotoHandler>(Orders.Sink))
            .Handle(new GetOpenOrderPhotoQuery(professional ?? Rafael, order, position), default);

    public async Task<IReadOnlyList<SentProposalView>> Sent(Guid? professional = null)
        => (await new ListSentProposalsHandler(Proposals, Clock).Handle(new ListSentProposalsQuery(professional ?? Rafael), default)).Value;

    public Task<Result<IReadOnlyList<OfferView>>> Offers(Guid order, Guid? client = null)
        => new ListOffersHandler(Proposals, Orders.Orders, Directory, Clock).Handle(new ListOffersQuery(client ?? OrderWorld.Client, order), default);

    public Task<Result<OfferProfileView>> Offer(Guid order, Guid proposal, Guid? client = null)
        => new GetOfferHandler(Proposals, Orders.Orders, Profiles, Orders.Catalog, Directory, Clock)
            .Handle(new GetOfferQuery(client ?? OrderWorld.Client, order, proposal), default);

    public Task<Result<Guid>> WhoOffers(Guid order, Guid proposal, Guid? client = null)
        => new FindOfferProfessionalHandler(Proposals, Orders.Orders, Clock)
            .Handle(new FindOfferProfessionalQuery(client ?? OrderWorld.Client, order, proposal), default);

    public Task<int> Dispatch()
        => new NoticeDispatcher(
                Orders.Notices, Profiles, new InMemoryWaitingList(Orders.Catalog, Orders.Notices), Orders.Catalog, new IbgeMunicipalityDirectory(),
                Proposals, Orders.Hires, Messages, Clock, new RecordingLogger<NoticeDispatcher>(Orders.Sink))
            .DispatchDue(default);
}
