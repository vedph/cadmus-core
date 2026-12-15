using System;
using System.Net;
using System.Net.Sockets;

namespace Cadmus.Api.Security;

/// <summary>
/// Network address checks used to prevent server-side request forgery
/// (SSRF), i.e. to prevent a server-side HTTP client from being used to
/// reach the server itself or its internal networks.
/// </summary>
public static class NetworkGuard
{
    // non-public IPv4 ranges (RFC 6890 special-purpose registry and others)
    private static readonly IPNetwork[] _nonPublicV4 =
    [
        IPNetwork.Parse("0.0.0.0/8"),        // "this" network
        IPNetwork.Parse("10.0.0.0/8"),       // private
        IPNetwork.Parse("100.64.0.0/10"),    // carrier-grade NAT
        IPNetwork.Parse("127.0.0.0/8"),      // loopback
        IPNetwork.Parse("169.254.0.0/16"),   // link-local (cloud metadata)
        IPNetwork.Parse("172.16.0.0/12"),    // private (Docker networks)
        IPNetwork.Parse("192.0.0.0/24"),     // IETF protocol assignments
        IPNetwork.Parse("192.0.2.0/24"),     // documentation
        IPNetwork.Parse("192.88.99.0/24"),   // 6to4 relay anycast
        IPNetwork.Parse("192.168.0.0/16"),   // private
        IPNetwork.Parse("198.18.0.0/15"),    // benchmarking
        IPNetwork.Parse("198.51.100.0/24"),  // documentation
        IPNetwork.Parse("203.0.113.0/24"),   // documentation
        IPNetwork.Parse("224.0.0.0/4"),      // multicast
        IPNetwork.Parse("240.0.0.0/4"),      // reserved and broadcast
    ];

    // non-public IPv6 ranges
    private static readonly IPNetwork[] _nonPublicV6 =
    [
        IPNetwork.Parse("::/128"),           // unspecified
        IPNetwork.Parse("::1/128"),          // loopback
        IPNetwork.Parse("100::/64"),         // discard
        IPNetwork.Parse("2001:db8::/32"),    // documentation
        IPNetwork.Parse("fc00::/7"),         // unique local
        IPNetwork.Parse("fe80::/10"),        // link-local
        IPNetwork.Parse("fec0::/10"),        // site-local (deprecated)
        IPNetwork.Parse("ff00::/8"),         // multicast
    ];

    // IPv6 ranges embedding an IPv4 address in their last 32 bits
    private static readonly IPNetwork _nat64 = IPNetwork.Parse("64:ff9b::/96");
    private static readonly IPNetwork _ipv4Compatible = IPNetwork.Parse("::/96");

    private static IPAddress GetEmbeddedIPv4(IPAddress address)
    {
        byte[] bytes = address.GetAddressBytes();
        return new IPAddress(bytes.AsSpan(12, 4));
    }

    /// <summary>
    /// Determines whether the specified address is a public (globally
    /// routable) address. Private, loopback, link-local (including cloud
    /// metadata endpoints like <c>169.254.169.254</c>), multicast, reserved
    /// and documentation addresses are not public. IPv4 addresses embedded
    /// in IPv6 addresses (IPv4-mapped, IPv4-compatible, NAT64) are checked
    /// as IPv4 addresses.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns>True if public.</returns>
    /// <exception cref="ArgumentNullException">address</exception>
    public static bool IsPublicAddress(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (address.IsIPv4MappedToIPv6)
                return IsPublicAddress(address.MapToIPv4());
            if (_nat64.Contains(address)
                || (_ipv4Compatible.Contains(address)
                    && !address.Equals(IPAddress.IPv6Any)
                    && !address.Equals(IPAddress.IPv6Loopback)))
            {
                return IsPublicAddress(GetEmbeddedIPv4(address));
            }

            foreach (IPNetwork network in _nonPublicV6)
            {
                if (network.Contains(address)) return false;
            }
            return true;
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            foreach (IPNetwork network in _nonPublicV4)
            {
                if (network.Contains(address)) return false;
            }
            return true;
        }

        // any other address family is not allowed
        return false;
    }
}
