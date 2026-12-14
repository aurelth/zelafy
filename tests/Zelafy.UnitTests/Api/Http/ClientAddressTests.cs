using System.Net;
using Zelafy.Api.Http;

namespace Zelafy.UnitTests.Api.Http;

public class ClientAddressTests
{
    [Fact]
    public void WithoutAnAddress_TheKeyIsUnknown()
    {
        ClientAddress.KeyOf(null).Should().Be(ClientAddress.Unknown);
    }

    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData("127.0.0.1", "127.0.0.1")]
    public void AnIpv4Address_IsItsOwnKey(string address, string expected)
    {
        ClientAddress.KeyOf(IPAddress.Parse(address)).Should().Be(expected);
    }

    [Fact]
    public void AnIpv4Client_ArrivingOnAnIpv6Socket_IsTheSameClientAsOnIpv4()
    {
        var mapped = IPAddress.Parse("::ffff:203.0.113.7");

        ClientAddress.KeyOf(mapped).Should().Be(ClientAddress.KeyOf(IPAddress.Parse("203.0.113.7")));
    }

    [Fact]
    public void Ipv6Addresses_OfTheSameSlash64_ShareTheKey()
    {
        var first = ClientAddress.KeyOf(IPAddress.Parse("2001:db8:1234:5678:1111:2222:3333:4444"));
        var second = ClientAddress.KeyOf(IPAddress.Parse("2001:db8:1234:5678:ffff:eeee:dddd:cccc"));

        first.Should().Be(second);
        first.Should().Be("2001:db8:1234:5678::/64");
    }

    [Fact]
    public void Ipv6Addresses_OfDifferentSlash64s_HaveDifferentKeys()
    {
        var first = ClientAddress.KeyOf(IPAddress.Parse("2001:db8:1234:5678::1"));
        var second = ClientAddress.KeyOf(IPAddress.Parse("2001:db8:1234:5679::1"));

        first.Should().NotBe(second);
    }

    [Fact]
    public void AnIpv6KeyAndAnIpv4Key_NeverCollide()
    {
        ClientAddress.KeyOf(IPAddress.IPv6Loopback).Should().NotBe(ClientAddress.KeyOf(IPAddress.Loopback));
    }

    [Fact]
    public void TheKeyOfAnIpv6Address_DoesNotKeepTheScopeId()
    {
        var scoped = IPAddress.Parse("fe80::1%3");

        ClientAddress.KeyOf(scoped).Should().Be("fe80::/64");
    }
}
