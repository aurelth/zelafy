namespace Zelafy.UnitTests.Marketplace;

public class PurgeDiscardedDocumentsHandlerTests
{
    [Fact]
    public async Task ErasesTheFilesOfTheReplacedAndRemovedDocuments_AndClearsTheList()
    {
        var world = new VerificationWorld();
        await world.Upload("id-front");
        await world.Upload("selfie");
        var replaced = world.Documents.Items.Single(item => item.Type == "id-front").StorageKey;
        var removed = world.Documents.Items.Single(item => item.Type == "selfie").StorageKey;
        await world.Upload("id-front");
        await world.Remove("selfie");

        var result = await world.Purge();

        result.Value.Should().Be(2);
        world.Discards.Pending.Should().BeEmpty();
        world.Storage.Files.Should().NotContainKey(replaced).And.NotContainKey(removed);
        world.Storage.Files.Should().HaveCount(1);
        world.Storage.Files.Keys.Should().Equal(world.Documents.Items.Single().StorageKey);
    }

    [Fact]
    public async Task WithNothingToErase_DoesNothing()
    {
        var world = new VerificationWorld();
        await world.Upload("id-front");

        var result = await world.Purge();

        result.Value.Should().Be(0);
        world.Storage.Files.Should().HaveCount(1);
    }

    [Fact]
    public async Task AFileThatCannotBeErased_StaysOnTheList_WithoutStoppingTheOthers_AndWithoutPersonalDataInTheLog()
    {
        var world = new VerificationWorld();
        world.Discards.Pending.AddRange(["verification/aaa/id-front/1", "verification/aaa/id-front/2", "verification/aaa/id-front/3"]);
        world.Storage.Files["verification/aaa/id-front/1"] = [1];
        world.Storage.Files["verification/aaa/id-front/2"] = [2];
        world.Storage.Files["verification/aaa/id-front/3"] = [3];
        world.Storage.FailOnDelete.Add("verification/aaa/id-front/2");

        var result = await world.Purge();

        result.Value.Should().Be(2);
        world.Discards.Pending.Should().Equal("verification/aaa/id-front/2");
        world.Storage.Files.Keys.Should().Equal("verification/aaa/id-front/2");
        var entry = world.Sink.Entries.Should().ContainSingle().Subject;
        entry.EventId.Should().Be(5001);
        entry.Properties["ExceptionType"].Should().Be(nameof(IOException));
        entry.Message.Should().NotContain("verification/").And.NotContain("aaa");
    }

    [Fact]
    public async Task ErasesAtMostOneBatchPerCall_AndTheRestWaitsForTheNext()
    {
        var world = new VerificationWorld();
        for (var i = 0; i < 60; i++)
        {
            world.Discards.Pending.Add($"verification/aaa/id-front/{i}");
        }

        var first = await world.Purge();
        var second = await world.Purge();

        first.Value.Should().Be(50);
        second.Value.Should().Be(10);
        world.Discards.Pending.Should().BeEmpty();
    }

    [Fact]
    public async Task ErasingAFileThatIsAlreadyGone_IsNotAProblem()
    {
        var world = new VerificationWorld();
        world.Discards.Pending.Add("verification/aaa/id-front/1");

        var result = await world.Purge();

        result.Value.Should().Be(1);
        world.Discards.Pending.Should().BeEmpty();
        world.Sink.Entries.Should().BeEmpty();
    }
}
