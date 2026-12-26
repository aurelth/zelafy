using Zelafy.SharedKernel.Storage;
using Zelafy.TestSupport;
using Zelafy.UnitTests.Storage;

namespace Zelafy.UnitTests.SharedKernel.Storage;

public class UploadsTests
{
    [Fact]
    public async Task WhatFits_IsReadFromWhereTheStreamIs()
    {
        using var source = new MemoryStream([1, 2, 3, 4, 5]) { Position = 2 };
        using var destination = new MemoryStream();

        (await source.ReadWithin(3, destination, default)).Should().BeTrue();

        destination.ToArray().Should().Equal(3, 4, 5);
    }

    [Fact]
    public async Task WhatDoesNotFit_IsRefusedWithoutReadingAByte_WhenTheSizeIsKnown()
    {
        using var source = new MemoryStream(new byte[5]);
        using var destination = new MemoryStream();

        (await source.ReadWithin(4, destination, default)).Should().BeFalse();

        source.Position.Should().Be(0);
        destination.Length.Should().Be(0);
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public async Task WhenTheSizeIsNotKnown_ItReadsAtMostOneByteOverTheLimit_AndSaysIfItFits(long limit, bool fits)
    {
        using var source = new UnseekableStream(new byte[5]);
        using var destination = new MemoryStream();

        (await source.ReadWithin(limit, destination, default)).Should().Be(fits);

        source.BytesRead.Should().BeLessThanOrEqualTo(limit + 1);
    }

    [Fact]
    public async Task ThePurge_NeverSwallowsACancellation()
    {
        var discards = new InMemoryDiscards();
        discards.Pending.Add("a");
        var failures = 0;

        var act = () => discards.Purge(new CanceledStorage(), _ => failures++, default);

        await act.Should().ThrowAsync<OperationCanceledException>();
        failures.Should().Be(0);
        discards.Pending.Should().Equal("a");
    }

    private sealed class CanceledStorage : IFileStorage
    {
        public Task Put(string key, Stream content, string contentType, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<Stream?> Open(string key, CancellationToken cancellationToken) => Task.FromResult<Stream?>(null);

        public Task Delete(string key, CancellationToken cancellationToken) => throw new OperationCanceledException();
    }
}
