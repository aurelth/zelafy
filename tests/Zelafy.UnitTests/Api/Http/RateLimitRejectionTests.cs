using System.Threading.RateLimiting;
using Zelafy.Api.Http;

namespace Zelafy.UnitTests.Api.Http;

public class RateLimitRejectionTests
{
    private sealed class FakeLease(TimeSpan? retryAfter) : RateLimitLease
    {
        public override bool IsAcquired => false;

        public override IEnumerable<string> MetadataNames => retryAfter is null ? [] : [MetadataName.RetryAfter.Name];

        public override bool TryGetMetadata(string metadataName, out object? metadata)
        {
            metadata = retryAfter;
            return retryAfter is not null && metadataName == MetadataName.RetryAfter.Name;
        }
    }

    [Theory]
    [InlineData(0.0, 1)]
    [InlineData(0.2, 1)]
    [InlineData(1.0, 1)]
    [InlineData(1.01, 2)]
    [InlineData(61.2, 62)]
    public void TheWait_IsRoundedUp_AndNeverBelowOneSecond(double seconds, int expected)
    {
        var lease = new FakeLease(TimeSpan.FromSeconds(seconds));

        RateLimitRejection.RetryAfterSeconds(lease).Should().Be(expected);
    }

    [Fact]
    public void WithoutAnInformedWait_TheClientIsToldToWaitAMinute()
    {
        RateLimitRejection.RetryAfterSeconds(new FakeLease(null)).Should().Be(60);
    }
}
