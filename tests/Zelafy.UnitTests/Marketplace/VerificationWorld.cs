using Zelafy.Marketplace.Application;
using Zelafy.Marketplace.Application.Features.PurgeDiscardedDocuments;
using Zelafy.Marketplace.Application.Features.RemoveVerificationDocument;
using Zelafy.Marketplace.Application.Features.SubmitVerification;
using Zelafy.Marketplace.Application.Features.UploadVerificationDocument;
using Zelafy.Marketplace.Domain;
using Zelafy.SharedKernel.Results;
using Zelafy.TestSupport;
using Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;

namespace Zelafy.UnitTests.Marketplace;

/// <summary>Tudo de que os handlers da verificação precisam, em memória, com uma profissional que já preencheu o perfil.</summary>
internal sealed class VerificationWorld
{
    public static readonly Guid UserId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    public static readonly string[] AllFour = ["id-front", "id-back", "selfie", "proof-of-address"];

    public VerificationWorld(bool withProfile = true)
    {
        Profiles = new InMemoryProfiles(Log);
        Documents = new InMemoryDocuments(Log);

        if (withProfile)
        {
            Profile = ProfessionalProfile.Create(UserId, ["cleaning"], ["blumenau"], null, Clock.GetUtcNow()).Value;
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
