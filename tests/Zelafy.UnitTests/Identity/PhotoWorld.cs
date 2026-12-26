using Zelafy.Identity.Application;
using Zelafy.Identity.Application.Features.GetCurrentUser;
using Zelafy.Identity.Application.Features.GetProfilePhoto;
using Zelafy.Identity.Application.Features.PurgeDiscardedPhotos;
using Zelafy.Identity.Application.Features.RemoveProfilePhoto;
using Zelafy.Identity.Application.Features.SetProfilePhoto;
using Zelafy.Identity.Application.Features.TakeDownProfilePhoto;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Results;
using Zelafy.TestSupport;
using Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;
using Zelafy.UnitTests.Storage;

namespace Zelafy.UnitTests.Identity;

/// <summary>Tudo de que os handlers da foto de perfil precisam, em memória, com uma pessoa que já concluiu o cadastro.</summary>
internal sealed class PhotoWorld
{
    private static readonly DateTimeOffset Start = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);

    public PhotoWorld(bool signedUp = true)
    {
        Person = User.Register(Guid.NewGuid(), PhoneNumber.Create("(47) 99123-4567").Value, Start);
        if (signedUp)
        {
            Person.CompleteProfile(PersonName.Create("Maria Souza").Value, UserRole.Client, "teste-1", Start).IsSuccess.Should().BeTrue();
        }

        Users.Items.Add(Person);
    }

    public User Person { get; }

    public FixedClock Clock { get; } = new(Start);

    public InMemoryUsers Users { get; } = new();

    public InMemoryDiscards Discards { get; } = new();

    public InMemoryStorage Storage { get; } = new();

    public LogSink Sink { get; } = new();

    public Task<Result<CurrentUser>> Set(byte[]? bytes = null, Guid? userId = null, Stream? content = null)
        => new SetProfilePhotoHandler(Users, Discards, Storage, Clock, new RecordingLogger<SetProfilePhotoHandler>(Sink))
            .Handle(new SetProfilePhotoCommand(userId ?? Person.Id, content ?? new MemoryStream(bytes ?? JpegFile.Square())), default);

    public Task<Result<CurrentUser>> Remove(Guid? userId = null)
        => new RemoveProfilePhotoHandler(new ProfilePhotoRemoval(Users, Discards, Clock))
            .Handle(new RemoveProfilePhotoCommand(userId ?? Person.Id), default);

    public Task<Result> TakeDown(Guid? userId = null)
        => new TakeDownProfilePhotoHandler(new ProfilePhotoRemoval(Users, Discards, Clock), new RecordingLogger<TakeDownProfilePhotoHandler>(Sink))
            .Handle(new TakeDownProfilePhotoCommand(userId ?? Person.Id), default);

    public Task<Result<ProfilePhotoContent>> Open(Guid? userId = null)
        => new GetProfilePhotoHandler(Users, Storage, new RecordingLogger<GetProfilePhotoHandler>(Sink))
            .Handle(new GetProfilePhotoQuery(userId ?? Person.Id), default);

    public Task<Result<int>> Purge()
        => new PurgeDiscardedPhotosHandler(Discards, Storage, new RecordingLogger<PurgeDiscardedPhotosHandler>(Sink))
            .Handle(new PurgeDiscardedPhotosCommand(), default);
}
