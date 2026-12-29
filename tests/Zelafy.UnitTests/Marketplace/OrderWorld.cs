using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Features.CancelOrder;
using Zelafy.Marketplace.Application.Features.Orders;
using Zelafy.Marketplace.Application.Features.SubmitOrder;
using Zelafy.Marketplace.Application.Hires;
using Zelafy.Marketplace.Application.Orders;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Catalog;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.Marketplace.Infrastructure.Cities;
using Zelafy.SharedKernel.PostalCodes;
using Zelafy.SharedKernel.Results;
using Zelafy.TestSupport;
using Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;
using Zelafy.UnitTests.Storage;

namespace Zelafy.UnitTests.Marketplace;

/// <summary>A procura de CEP que responde o que o teste mandar.</summary>
internal sealed class PostalCodesStub : IPostalCodeDirectory
{
    public PostalCodeAddress? Address { get; set; }

    public PostalCodeLookup Outcome { get; set; } = PostalCodeLookup.Unavailable;

    public List<string> Asked { get; } = [];

    public Task<PostalCodeLookup> Find(string postalCode, Func<PostalCodeAddress, bool> isUsable, CancellationToken cancellationToken)
    {
        Asked.Add(postalCode);
        return Task.FromResult(Address is not null && isUsable(Address) ? PostalCodeLookup.Found(Address) : Outcome);
    }
}

/// <summary>A lista de espera em memória. Chamar as cidades ligadas, como no banco, tira da lista e cria o aviso.</summary>
internal sealed class InMemoryWaitingList(InMemoryCatalog? catalog = null, InMemoryNotices? notices = null) : IWaitingListRepository
{
    public List<WaitingListEntry> Entries { get; } = [];

    public Task<bool> Contains(Guid userId, int ibgeCode, CancellationToken cancellationToken)
        => Task.FromResult(Entries.Any(entry => entry.UserId == userId && entry.IbgeCode == ibgeCode));

    public Task Add(WaitingListEntry entry, CancellationToken cancellationToken)
    {
        Entries.Add(entry);
        return Task.CompletedTask;
    }

    public Task CallOpenCities(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var open = catalog?.Cities.Where(city => city.IsActive).Select(city => city.IbgeCode).ToHashSet() ?? [];
        foreach (var entry in Entries.Where(entry => open.Contains(entry.IbgeCode)).ToList())
        {
            Entries.Remove(entry);
            notices!.Items.Add(Notice.ForOpenCity(entry.UserId, entry.IbgeCode, now));
        }

        return Task.CompletedTask;
    }
}

internal sealed class InMemoryOrders : IOrderRepository
{
    public List<Order> Items { get; } = [];

    public List<OrderPhoto> Photos { get; } = [];

    public List<Guid> Locked { get; } = [];

    public bool FailOnAdd { get; set; }

    public Task Lock(Guid clientId, CancellationToken cancellationToken)
    {
        Locked.Add(clientId);
        return Task.CompletedTask;
    }

    public Task<Order?> Find(Guid clientId, Guid orderId, CancellationToken cancellationToken)
        => Task.FromResult(Items.SingleOrDefault(order => order.Id == orderId && order.ClientId == clientId));

    public Task<bool> Exists(Guid orderId, CancellationToken cancellationToken) => Task.FromResult(Items.Any(order => order.Id == orderId));

    public Task<int> CountOpen(Guid clientId, CancellationToken cancellationToken)
        => Task.FromResult(Items.Count(order => order.ClientId == clientId && order.Status == OrderStatus.Open));

    public Task<IReadOnlyList<Order>> List(Guid clientId, int limit, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<Order>>([.. Items.Where(order => order.ClientId == clientId).Take(limit)]);

    public Task<IReadOnlyList<OrderPhoto>> ListPhotos(Guid orderId, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<OrderPhoto>>([.. Photos.Where(photo => photo.OrderId == orderId).OrderBy(photo => photo.Position)]);

    public Task Add(Order order, IReadOnlyList<OrderPhoto> photos, CancellationToken cancellationToken)
    {
        if (FailOnAdd)
        {
            throw new InvalidOperationException("o banco caiu");
        }

        Items.Add(order);
        Photos.AddRange(photos);
        return Task.CompletedTask;
    }

    public Task Cancel(Order order, CancellationToken cancellationToken)
    {
        Photos.RemoveAll(photo => photo.OrderId == order.Id);
        return Task.CompletedTask;
    }
}

/// <summary>Tudo de que o pedido precisa, em memória: a Elétrica com o Chuveiro e as perguntas dele, e Blumenau ligada.</summary>
internal sealed class OrderWorld
{
    public const int Blumenau = 4202404;

    public static readonly Guid Client = Guid.Parse("11111111-2222-3333-4444-555555555555");

    public static readonly PostalCodeAddress StreetAddress = new("89010100", "Rua de Teste", "Centro", "Blumenau", "SC", null);

    /// <summary>Um CEP que vale para a cidade toda.</summary>
    public static readonly PostalCodeAddress WholeCity = new("88220000", null, null, "Itapema", "SC", null);

    public OrderWorld()
    {
        Proposals = new InMemoryProposals(Orders);
        Hires = new InMemoryHires(Orders);
        Catalog.Categories.Add(TestCatalog.ACategory("electrical", active: true, name: "Elétrica"));
        Catalog.Services.Add(TestCatalog.AService("electrical-shower", "electrical", active: true, name: "Chuveiro"));
        Catalog.Services.Add(TestCatalog.AService("electrical-off", "electrical", position: 2));
        Ask("electrical-shower", ("O que você precisa?", QuestionKind.One, true, ["Instalar", "Trocar"]), ("Quantos?", QuestionKind.Number, false, []));
        Ask(null, ("Como é o imóvel?", QuestionKind.One, true, ["Casa", "Apartamento"]));
        Open(new Municipality(Blumenau, "Blumenau", "SC"));
        PostalCodes.Address = StreetAddress;
    }

    public InMemoryCatalog Catalog { get; } = new();

    public InMemoryOrders Orders { get; } = new();

    public InMemoryNotices Notices { get; } = new();

    public InMemoryStorage Storage { get; } = new();

    public InMemoryDiscards Discards { get; } = new();

    public PostalCodesStub PostalCodes { get; } = new();

    public MovableClock Clock { get; } = new(new DateTimeOffset(2026, 12, 28, 19, 0, 0, TimeSpan.Zero));

    public LogSink Sink { get; } = new();

    public CatalogQuestion Question(string text) => Catalog.Questions.Single(question => question.Text == text);

    public void Open(Municipality municipality)
    {
        var city = ServedCity.Add(municipality, Catalog.Cities).Value;
        city.SetActive(true);
        Catalog.Cities.Add(city);
    }

    public void Ask(string? service, params (string Text, QuestionKind Kind, bool Required, string[] Options)[] questions)
    {
        Catalog.Questions.RemoveAll(question => question.ServiceCode == service);
        Catalog.Questions.AddRange(CatalogQuestion.BuildList(
            service,
            [.. questions.Select(q => new QuestionDraft(null, q.Text, q.Kind, q.Required, q.Options))],
            []).Value);
    }

    /// <summary>Um pedido que serve, para o teste estragar uma coisa só.</summary>
    public OrderInput AnOrder(Guid? id = null) => AnOrderOf("O que você precisa?", "Trocar", id);

    /// <summary>O mesmo pedido, com a pergunta própria do serviço trocada (ver <see cref="Ask"/>).</summary>
    public OrderInput AnOrderOf(string question, string answer, Guid? id = null) => new(
        id ?? Guid.NewGuid(),
        "electrical-shower",
        [new AnswerInput(Question(question).Id, [answer]), new AnswerInput(Question("Como é o imóvel?").Id, ["Apartamento"])],
        "89010-100",
        null,
        null,
        "120",
        "Apto 302",
        "O chuveiro parou de esquentar.",
        "date",
        new DateOnly(2027, 1, 5),
        "any");

    public Task<Result<OrderView>> Submit(OrderInput? order, Guid? client = null, params byte[][] photos)
        => new SubmitOrderHandler(
                Orders, Catalog, PostalCodes, new IbgeMunicipalityDirectory(), Notices, Storage, Clock, new RecordingLogger<SubmitOrderHandler>(Sink))
            .Handle(new SubmitOrderCommand(client ?? Client, order, [.. photos.Select(photo => new MemoryStream(photo))]), default);

    /// <summary>O provedor de mentira que o Development usa, embrulhado para o teste poder pôr um erro no caminho.</summary>
    public GatewayStub Gateway { get; } = new();

    public InMemoryProposals Proposals { get; }

    public InMemoryHires Hires { get; }

    public FakeDirectory Directory { get; } = new();

    public FakeContacts Contacts { get; } = new();

    internal HireSettlement Settlement => new(Gateway, Hires, Proposals, Notices, Clock, new RecordingLogger<HireSettlement>(Sink));

    internal HireReader Reader => new(Hires, Proposals, Directory, Contacts, Gateway, Clock);

    public Task<Result<OrderView>> Get(Guid id, Guid? client = null)
        => new GetOrderHandler(Orders, Reader).Handle(new GetOrderQuery(client ?? Client, id), default);

    public async Task<IReadOnlyList<OrderSummaryView>> List(Guid? client = null)
        => (await new ListOrdersHandler(Orders, Proposals, Hires, Directory, Clock).Handle(new ListOrdersQuery(client ?? Client), default)).Value;

    public Task<Result<OrderView>> Cancel(Guid id, Guid? client = null)
        => new CancelOrderHandler(Orders, Hires, Settlement, Reader, Discards, Clock).Handle(new CancelOrderCommand(client ?? Client, id), default);

    public Task<Result<OrderPhotoContent>> OpenPhoto(Guid id, int position, Guid? client = null)
        => new GetOrderPhotoHandler(Orders, Storage, new RecordingLogger<GetOrderPhotoHandler>(Sink))
            .Handle(new GetOrderPhotoQuery(client ?? Client, id, position), default);

    public static byte[] Photo(int width = 1600, int height = 1200) => new JpegFile().Tables().Frame(width, height).Scan().End();
}
