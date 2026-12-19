using Amazon.S3;
using Zelafy.Marketplace.Infrastructure.Storage;
using Zelafy.TestSupport;

namespace Zelafy.IntegrationTests.Marketplace;

/// <summary>
/// O adaptador do S3 falando pela rede com um S3 de mentira que confere a assinatura de cada pedido (chave, região e
/// caminho): o que vale aqui vale para o S3 de verdade, menos o que só a conta da AWS decide (as permissões do usuário).
/// </summary>
public sealed class S3DocumentStorageTests : IAsyncLifetime
{
    private readonly FakeS3Server _s3 = FakeS3Server.Start();

    private readonly List<S3DocumentStorage> _created = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        foreach (var storage in _created)
        {
            storage.Dispose();
        }

        await _s3.DisposeAsync();
    }

    private S3StorageOptions Options() => new()
    {
        BucketName = FakeS3Server.BucketName,
        Region = FakeS3Server.Region,
        AccessKeyId = FakeS3Server.AccessKeyId,
        SecretAccessKey = FakeS3Server.SecretAccessKey,
        ServiceUrl = _s3.Url,
    };

    private S3DocumentStorage Storage(Action<S3StorageOptions>? change = null)
    {
        var options = Options();
        change?.Invoke(options);
        var storage = new S3DocumentStorage(S3ClientFactory.Create(options), options.BucketName);
        _created.Add(storage);
        return storage;
    }

    private static string NewKey() => $"verification/{Guid.NewGuid():N}/selfie/{Guid.NewGuid():N}";

    private static async Task<byte[]> ReadAll(Stream? stream)
    {
        stream.Should().NotBeNull();
        await using (stream)
        {
            using var copy = new MemoryStream();
            await stream!.CopyToAsync(copy);
            return copy.ToArray();
        }
    }

    [Fact]
    public async Task WhatIsPut_IsStoredUnderTheKeyWithItsType_AndCanBeReadBackByteForByte()
    {
        var storage = Storage();
        var key = NewKey();
        var photo = Photos.Jpeg(4096);

        await storage.Put(key, new MemoryStream(photo), "image/jpeg", default);

        _s3.Find(key)!.Content.Should().Equal(photo);
        _s3.Find(key)!.ContentType.Should().Be("image/jpeg");
        (await ReadAll(await storage.Open(key, default))).Should().Equal(photo);
    }

    [Fact]
    public async Task APhotoOfTheLargestSize_GoesAndComesBack()
    {
        var storage = Storage();
        var key = NewKey();
        var photo = Photos.Jpeg(10 * 1024 * 1024);

        await storage.Put(key, new MemoryStream(photo), "image/jpeg", default);

        (await ReadAll(await storage.Open(key, default))).Should().Equal(photo);
    }

    [Fact]
    public async Task ThePutReadsFromTheCurrentPositionOfTheStreamToTheEnd()
    {
        var storage = Storage();
        var key = NewKey();
        var stream = new MemoryStream([1, 2, 3, 4, 5, 6]) { Position = 2 };

        await storage.Put(key, stream, "image/png", default);

        _s3.Find(key)!.Content.Should().Equal(3, 4, 5, 6);
    }

    [Fact]
    public async Task ThePutLeavesTheStreamOfTheCallerOpen()
    {
        var storage = Storage();
        var stream = new MemoryStream([1, 2, 3]);

        await storage.Put(NewKey(), stream, "image/png", default);

        stream.CanRead.Should().BeTrue("quem abriu o fluxo é quem o fecha");
    }

    [Fact]
    public async Task AStreamThatCannotSeek_IsPutAllTheSame()
    {
        var storage = Storage();
        var key = NewKey();
        var photo = Photos.Png(3000);

        await storage.Put(key, new UnseekableStream(photo), "image/png", default);

        _s3.Find(key)!.Content.Should().Equal(photo);
    }

    [Fact]
    public async Task PuttingAgainUnderTheSameKey_ReplacesTheFile()
    {
        var storage = Storage();
        var key = NewKey();
        await storage.Put(key, new MemoryStream([1, 1, 1]), "image/png", default);

        await storage.Put(key, new MemoryStream([2, 2]), "image/jpeg", default);

        _s3.Find(key)!.Content.Should().Equal(2, 2);
        _s3.Find(key)!.ContentType.Should().Be("image/jpeg");
    }

    [Fact]
    public async Task OpeningWhatDoesNotExist_GivesNothing()
    {
        var storage = Storage();

        (await storage.Open(NewKey(), default)).Should().BeNull();
    }

    [Fact]
    public async Task TheOpenedFile_IsACopyThatCannotBeWrittenTo()
    {
        var storage = Storage();
        var key = NewKey();
        await storage.Put(key, new MemoryStream([9, 9, 9]), "image/png", default);

        await using var opened = await storage.Open(key, default);

        opened!.CanWrite.Should().BeFalse();
        opened.Length.Should().Be(3);
    }

    [Fact]
    public async Task Deleting_RemovesTheFile_AndDeletingWhatIsNotThereIsNotAnError()
    {
        var storage = Storage();
        var key = NewKey();
        await storage.Put(key, new MemoryStream([1]), "image/png", default);

        await storage.Delete(key, default);
        await storage.Delete(key, default);
        await storage.Delete(NewKey(), default);

        _s3.Find(key).Should().BeNull();
        (await storage.Open(key, default)).Should().BeNull();
    }

    [Fact]
    public async Task ABucketThatDoesNotExist_IsAnError_NotAMissingFile()
    {
        var storage = Storage(options => options.BucketName = "bucket-que-nao-existe");

        var open = () => storage.Open(NewKey(), default);

        (await open.Should().ThrowAsync<AmazonS3Exception>()).Which.ErrorCode.Should().Be("NoSuchBucket");
    }

    [Fact]
    public async Task APermissionDenied_IsAnError_NotAMissingFile()
    {
        var storage = Storage();
        _s3.FailNext(403, "AccessDenied");

        var open = () => storage.Open(NewKey(), default);

        (await open.Should().ThrowAsync<AmazonS3Exception>()).Which.ErrorCode.Should().Be("AccessDenied");
    }

    [Fact]
    public async Task EveryRequestIsSignedWithTheConfiguredKeyAndRegion_AndTheWrongOnesAreRefused()
    {
        var wrongSecret = Storage(options => options.SecretAccessKey = "outra-chave-secreta-que-nao-confere-0000");
        var wrongRegion = Storage(options => options.Region = "us-east-1");
        var wrongKeyId = Storage(options => options.AccessKeyId = "AKIAOUTRACHAVE0000000");
        var right = Storage();
        var key = NewKey();

        await right.Put(key, new MemoryStream([1]), "image/png", default);

        (await ((Func<Task>)(() => wrongSecret.Put(NewKey(), new MemoryStream([1]), "image/png", default)))
            .Should().ThrowAsync<AmazonS3Exception>()).Which.ErrorCode.Should().Be("SignatureDoesNotMatch");
        (await ((Func<Task>)(() => wrongRegion.Put(NewKey(), new MemoryStream([1]), "image/png", default)))
            .Should().ThrowAsync<AmazonS3Exception>()).Which.ErrorCode.Should().Be("AuthorizationHeaderMalformed");
        (await ((Func<Task>)(() => wrongKeyId.Put(NewKey(), new MemoryStream([1]), "image/png", default)))
            .Should().ThrowAsync<AmazonS3Exception>()).Which.ErrorCode.Should().Be("InvalidAccessKeyId");
        _s3.Keys().Should().ContainSingle().Which.Should().Be(key, "so o pedido bem assinado guardou algo");
    }

    [Fact]
    public async Task TheBucketGoesInThePath_AndNothingPublicIsAskedFor()
    {
        var storage = Storage();
        var key = NewKey();

        await storage.Put(key, new MemoryStream([1]), "image/png", default);
        await storage.Open(key, default);
        await storage.Delete(key, default);

        _s3.Requests.Select(request => request.Method).Should().Equal("PUT", "GET", "DELETE");
        _s3.Requests.Should().OnlyContain(request => request.Path.StartsWith($"/{FakeS3Server.BucketName}/verification/", StringComparison.Ordinal));
        _s3.Requests.Should().OnlyContain(request => !request.Headers.ContainsKey("x-amz-acl"), "o bucket é privado: nenhum pedido pede acesso público");
    }

    [Fact]
    public async Task AServerThatKeepsFailing_IsRetriedTwice_ThenTheErrorComesOut()
    {
        var storage = Storage();
        _s3.FailNext(500, "InternalError", times: 1 + S3ClientFactory.MaxRetries);

        var put = () => storage.Put(NewKey(), new MemoryStream([1]), "image/png", default);

        (await put.Should().ThrowAsync<AmazonS3Exception>()).Which.ErrorCode.Should().Be("InternalError");
        _s3.Requests.Should().HaveCount(1 + S3ClientFactory.MaxRetries);
        _s3.PendingFaults.Should().Be(0);
    }

    [Fact]
    public async Task AServerThatFailsOnce_IsRetriedAndTheFileIsStored()
    {
        var storage = Storage();
        var key = NewKey();
        _s3.FailNext(503, "SlowDown");

        await storage.Put(key, new MemoryStream([7, 7]), "image/png", default);

        _s3.Find(key)!.Content.Should().Equal(7, 7);
        _s3.Requests.Should().HaveCount(2);
    }

    [Fact]
    public async Task ACancelledRequest_SendsNothing()
    {
        var storage = Storage();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        var put = () => storage.Put(NewKey(), new MemoryStream([1]), "image/png", cancelled.Token);

        await put.Should().ThrowAsync<OperationCanceledException>();
        _s3.Keys().Should().BeEmpty();
    }

    [Fact]
    public async Task ABlankKeyOrType_IsRefusedBeforeAnyRequest()
    {
        var storage = Storage();

        var noKey = () => storage.Put(" ", new MemoryStream([1]), "image/png", default);
        var noType = () => storage.Put(NewKey(), new MemoryStream([1]), "", default);
        var noKeyToOpen = () => storage.Open("", default);
        var noKeyToDelete = () => storage.Delete(" ", default);

        await noKey.Should().ThrowAsync<ArgumentException>();
        await noType.Should().ThrowAsync<ArgumentException>();
        await noKeyToOpen.Should().ThrowAsync<ArgumentException>();
        await noKeyToDelete.Should().ThrowAsync<ArgumentException>();
        _s3.Requests.Should().BeEmpty();
    }
}
