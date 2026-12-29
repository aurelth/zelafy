using Zelafy.Marketplace.Application;
using Zelafy.Marketplace.Application.Features.ApproveVerification;
using Zelafy.Marketplace.Application.Features.GetVerificationCase;
using Zelafy.Marketplace.Application.Features.GetVerificationDocument;
using Zelafy.Marketplace.Application.Features.ListVerificationQueue;
using Zelafy.Marketplace.Application.Features.PurgeDiscardedDocuments;
using Zelafy.Marketplace.Application.Features.RemoveVerificationDocument;
using Zelafy.Marketplace.Application.Features.RequestVerificationAdjustment;
using Zelafy.Marketplace.Application.Features.SubmitVerification;
using Zelafy.Marketplace.Application.Features.UploadVerificationDocument;
using Zelafy.Marketplace.Application.Notices;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Infrastructure.Cities;
using Zelafy.SharedKernel.Results;
using Zelafy.TestSupport;
using Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;
using Zelafy.UnitTests.Storage;

namespace Zelafy.UnitTests.Marketplace;

/// <summary>Tudo de que os handlers da verificação precisam, em memória, com uma profissional que já preencheu o perfil.</summary>
internal sealed class VerificationWorld
{
    public static readonly Guid UserId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    /// <summary>Quem da equipe decide nos testes: outra pessoa, nunca a dona do cadastro.</summary>
    public static readonly Guid ReviewerId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    public static readonly string[] AllFour = ["id-front", "id-back", "selfie", "proof-of-address"];

    public VerificationWorld(bool withProfile = true)
    {
        Profiles = new InMemoryProfiles(Log);
        Documents = new InMemoryDocuments(Log);
        Messages = new FakeTextMessages();
        WaitingList = new InMemoryWaitingList(Catalog, Notices);

        if (withProfile)
        {
            Profile = ProfessionalProfile.Create(UserId, ["cleaning"], ["blumenau"], null, TestCatalog.Options, Clock.GetUtcNow()).Value;
            Profiles.Items.Add(Profile);
        }
    }

    public CallLog Log { get; } = new();

    public MovableClock Clock { get; } = new(new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero));

    public InMemoryProfiles Profiles { get; }

    public InMemoryDocuments Documents { get; }

    public InMemoryDiscards Discards { get; } = new();

    public InMemoryStorage Storage { get; } = new();

    public LogSink Sink { get; } = new();

    public InMemoryNotices Notices { get; } = new();

    public InMemoryCatalog Catalog { get; } = new();

    public InMemoryWaitingList WaitingList { get; }

    public InMemoryProposals Proposals { get; } = new(new InMemoryOrders());

    public InMemoryHires Hires { get; } = new(new InMemoryOrders());

    public FakeDirectory Directory { get; } = new();

    public FakeTextMessages Messages { get; }

    public ProfessionalProfile Profile { get; } = null!;

    public Task<Result<VerificationView>> Upload(
        string? type,
        byte[]? bytes = null,
        string? fileName = "foto.jpg",
        Guid? userId = null,
        Stream? content = null)
    {
        var handler = new UploadVerificationDocumentHandler(
            Profiles,
            Documents,
            Discards,
            Storage,
            Clock,
            new RecordingLogger<UploadVerificationDocumentHandler>(Sink));
        var command = new UploadVerificationDocumentCommand(userId ?? UserId, type, fileName, content ?? new MemoryStream(bytes ?? Photos.Jpeg()));
        return handler.Handle(command, default);
    }

    public Task<Result<VerificationView>> Remove(string? type, Guid? userId = null)
        => new RemoveVerificationDocumentHandler(Profiles, Documents, Discards, Clock)
            .Handle(new RemoveVerificationDocumentCommand(userId ?? UserId, type), default);

    public Task<Result<VerificationView>> Submit(Guid? userId = null)
        => new SubmitVerificationHandler(Profiles, Documents, Clock)
            .Handle(new SubmitVerificationCommand(userId ?? UserId), default);

    public Task<Result> Approve(Guid? userId = null, Guid? reviewerId = null)
        => new ApproveVerificationHandler(Profiles, Notices, Clock)
            .Handle(new ApproveVerificationCommand(reviewerId ?? ReviewerId, userId ?? UserId), default);

    public Task<Result> RequestAdjustment(string? note, Guid? userId = null, Guid? reviewerId = null)
        => new RequestVerificationAdjustmentHandler(Profiles, Notices, Clock)
            .Handle(new RequestVerificationAdjustmentCommand(reviewerId ?? ReviewerId, userId ?? UserId, note), default);

    public Task<Result<VerificationQueueView>> Queue(string? status = null)
        => new ListVerificationQueueHandler(Profiles, Directory).Handle(new ListVerificationQueueQuery(status), default);

    public Task<Result<VerificationCaseView>> Case(Guid? userId = null)
        => new GetVerificationCaseHandler(Profiles, Documents, Directory).Handle(new GetVerificationCaseQuery(userId ?? UserId), default);

    public Task<Result<VerificationDocumentContent>> OpenDocument(string? type, Guid? userId = null)
        => new GetVerificationDocumentHandler(Profiles, Documents, Storage, new RecordingLogger<GetVerificationDocumentHandler>(Sink))
            .Handle(new GetVerificationDocumentQuery(userId ?? UserId, type), default);

    public NoticeDispatcher Dispatcher()
        => new(Notices, Profiles, WaitingList, Catalog, new IbgeMunicipalityDirectory(), Proposals, Hires, Messages, Clock, new RecordingLogger<NoticeDispatcher>(Sink));

    /// <summary>Manda o que está na hora e devolve quantos SMS o provedor aceitou.</summary>
    public Task<int> Dispatch() => Dispatcher().DispatchDue(default);

    /// <summary>
    /// Do cadastro vazio até "em análise": os quatro documentos e o envio para análise. É só a preparação: o que ela grava
    /// não entra na conta de quem o teste confere depois (a lista de gravações da verificação volta a vazia).
    /// </summary>
    public async Task SubmitForReview()
    {
        await UploadAll();
        (await Submit()).IsSuccess.Should().BeTrue();
        Profiles.VerificationUpdated.Clear();
    }

    public Task<Result<int>> Purge()
        => new PurgeDiscardedDocumentsHandler(Discards, Storage, new RecordingLogger<PurgeDiscardedDocumentsHandler>(Sink))
            .Handle(new PurgeDiscardedDocumentsCommand(), default);

    /// <summary>Envia os quatro documentos, cada um com uma foto válida.</summary>
    public async Task UploadAll()
    {
        foreach (var type in AllFour)
        {
            (await Upload(type)).IsSuccess.Should().BeTrue();
        }
    }
}
