using Microsoft.Extensions.Options;
using Zelafy.Storage;

namespace Zelafy.UnitTests.Storage;

public class FileStorageTests
{
    private static MemoryStream Bytes(int length, byte fill = 7) => new(Enumerable.Repeat(fill, length).ToArray());

    [Fact]
    public async Task WhatIsPut_CanBeReadBack_AndDeleting_RemovesIt()
    {
        var storage = new InMemoryFileStorage();

        await storage.Put("a/b", Bytes(10), "image/jpeg", default);

        storage.Read("a/b").Should().HaveCount(10);
        storage.Count.Should().Be(1);
        storage.UsedBytes.Should().Be(10);

        await storage.Delete("a/b", default);

        storage.Read("a/b").Should().BeNull();
        storage.Count.Should().Be(0);
        storage.UsedBytes.Should().Be(0);
    }

    [Fact]
    public async Task ReadingWhatWasNeverPut_GivesNothing_AndDeletingItIsNotAnError()
    {
        var storage = new InMemoryFileStorage();

        storage.Read("nao-existe").Should().BeNull();
        await storage.Delete("nao-existe", default);

        storage.UsedBytes.Should().Be(0);
    }

    [Fact]
    public async Task PuttingAgainUnderTheSameKey_ReplacesTheFile_AndTheCountOfBytesFollows()
    {
        var storage = new InMemoryFileStorage();
        await storage.Put("k", Bytes(100), "image/png", default);

        await storage.Put("k", Bytes(30, fill: 9), "image/png", default);

        storage.Read("k").Should().OnlyContain(value => value == 9).And.HaveCount(30);
        storage.UsedBytes.Should().Be(30);
        storage.Count.Should().Be(1);
    }

    [Fact]
    public async Task APhotoThatWouldExceedTheCapacity_IsRefused_AndNothingIsStoredOfIt()
    {
        var storage = new InMemoryFileStorage();
        var chunk = 10 * 1024 * 1024;
        var fits = (int)(InMemoryFileStorage.CapacityBytes / chunk);
        for (var i = 0; i < fits; i++)
        {
            await storage.Put($"k{i}", Bytes(chunk), "image/jpeg", default);
        }

        var act = () => storage.Put("extra", Bytes(chunk), "image/jpeg", default);

        await act.Should().ThrowAsync<InvalidOperationException>();
        storage.Read("extra").Should().BeNull();
        storage.UsedBytes.Should().Be((long)fits * chunk);
    }

    [Fact]
    public async Task ReplacingAFile_NeverCountsItTwiceAgainstTheCapacity()
    {
        var storage = new InMemoryFileStorage();
        var chunk = 10 * 1024 * 1024;
        var fits = (int)(InMemoryFileStorage.CapacityBytes / chunk);
        for (var i = 0; i < fits; i++)
        {
            await storage.Put($"k{i}", Bytes(chunk), "image/jpeg", default);
        }

        var act = () => storage.Put("k0", Bytes(chunk), "image/jpeg", default);

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task ManyPutsAndDeletesAtTheSameTime_KeepTheCountOfBytesExact()
    {
        var storage = new InMemoryFileStorage();

        await Task.WhenAll(Enumerable.Range(0, 200).Select(async i =>
        {
            await storage.Put($"k{i}", Bytes(100), "image/jpeg", default);
            if (i % 2 == 0)
            {
                await storage.Delete($"k{i}", default);
            }
        }));

        storage.Count.Should().Be(100);
        storage.UsedBytes.Should().Be(100 * 100);
    }

    [Fact]
    public async Task OnlyTheKeysOfThatPerson_AreListed()
    {
        var storage = new InMemoryFileStorage();
        var me = Guid.NewGuid();
        var other = Guid.NewGuid();
        await storage.Put($"verification/{me:N}/selfie/2", Bytes(1), "image/png", default);
        await storage.Put($"verification/{me:N}/id-back/1", Bytes(1), "image/png", default);
        await storage.Put($"verification/{other:N}/selfie/9", Bytes(1), "image/png", default);
        await storage.Put($"profile-photos/{me:N}/3", Bytes(1), "image/jpeg", default);

        storage.KeysOf(me).Should().Equal($"verification/{me:N}/id-back/1", $"verification/{me:N}/selfie/2");
        storage.KeysOf(me, "profile-photos").Should().Equal($"profile-photos/{me:N}/3");
    }

    [Fact]
    public async Task WithoutAConfiguredStorage_PuttingFailsAndSaysWhatIsMissing_ButDeletingIsHarmless()
    {
        var storage = new UnconfiguredFileStorage();

        var put = () => storage.Put("k", Bytes(1), "image/png", default);

        (await put.Should().ThrowAsync<InvalidOperationException>()).WithMessage("*Marketplace:Documents:Storage*");
        await storage.Delete("k", default);
    }

    private static ValidateOptionsResult Validate(string storage, string environment)
        => new FileStorageOptionsValidator(new FakeHostEnvironment(environment))
            .Validate(null, new FileStorageOptions { Storage = storage });

    [Theory]
    [InlineData("", "Production")]
    [InlineData("", "Dev")]
    [InlineData("Memory", "Dev")]
    [InlineData("memory", "Development")]
    [InlineData("Memory", "Testing")]
    [InlineData("Memory", "Staging")]
    public void TheseSettings_AreAccepted(string storage, string environment)
    {
        Validate(storage, environment).Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData("Memory")]
    [InlineData("memory")]
    public void TheMemoryStorage_IsNotAllowedInProduction(string storage)
    {
        var result = Validate(storage, "Production");

        result.Failed.Should().BeTrue();
        result.Failures.Should().ContainSingle().Which.Should().Contain("Marketplace:Documents:Storage").And.Contain("produção");
    }

    [Theory]
    [InlineData("Blob", "Dev")]
    [InlineData("Disk", "Production")]
    [InlineData(" ", "Dev")]
    public void AnUnknownStorage_IsRefusedEverywhere_AndTheFailureNamesTheSetting(string storage, string environment)
    {
        var result = Validate(storage, environment);

        result.Failed.Should().BeTrue();
        result.Failures.Should().ContainSingle().Which.Should().Contain("Marketplace:Documents:Storage").And.Contain("Memory");
    }

    [Fact]
    public async Task OpeningWhatWasPut_GivesTheSameBytes_ThroughACopyThatCannotChangeTheStoredFile()
    {
        var storage = new InMemoryFileStorage();
        await storage.Put("a/b", Bytes(10, fill: 9), "image/jpeg", default);

        await using (var opened = await storage.Open("a/b", default))
        {
            opened.Should().NotBeNull();
            opened!.CanWrite.Should().BeFalse();
            using var copy = new MemoryStream();
            await opened.CopyToAsync(copy);
            copy.ToArray().Should().Equal(Enumerable.Repeat((byte)9, 10));
        }

        storage.Read("a/b").Should().HaveCount(10);
        await using var again = await storage.Open("a/b", default);
        again.Should().NotBeNull("abrir não consome o arquivo: o Admin pode abrir a mesma foto de novo");
    }

    [Fact]
    public async Task OpeningWhatWasNeverPut_GivesNothing()
    {
        var storage = new InMemoryFileStorage();

        (await storage.Open("nao-existe", default)).Should().BeNull();
    }

    [Fact]
    public async Task OpeningWhatWasDeleted_GivesNothing()
    {
        var storage = new InMemoryFileStorage();
        await storage.Put("a/b", Bytes(10), "image/jpeg", default);
        await storage.Delete("a/b", default);

        (await storage.Open("a/b", default)).Should().BeNull();
    }

    [Fact]
    public async Task WithoutAStorageConfigured_OpeningFailsLoudly_JustLikeKeeping()
    {
        var storage = new UnconfiguredFileStorage();

        var act = () => storage.Open("a/b", default);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }
}
