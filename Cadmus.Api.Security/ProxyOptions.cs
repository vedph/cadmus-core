using System;

namespace Cadmus.Api.Security;

/// <summary>
/// Options for <see cref="SafeProxyService"/>, read from the <c>Proxy</c>
/// configuration section. In Docker, set them via environment variables
/// like <c>PROXY__ALLOWEDHOSTS__0</c>.
/// </summary>
public sealed class ProxyOptions
{
    /// <summary>
    /// The default configuration section name.
    /// </summary>
    public const string SectionName = "Proxy";

    /// <summary>
    /// Gets or sets the hosts the proxy can access. When empty, any public
    /// host is allowed. Each entry is either a host name (e.g.
    /// <c>lookup.dbpedia.org</c>), matched exactly, or a wildcard like
    /// <c>*.dbpedia.org</c>, matching any subdomain of it (but not
    /// <c>dbpedia.org</c> itself). Matching ignores case.
    /// </summary>
    public string[]? AllowedHosts { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the proxy can access hosts
    /// in private, loopback or link-local networks. This is false by default,
    /// to prevent the proxy from being used to reach internal services (e.g.
    /// the databases in the API Docker network). Enable it only when the
    /// proxy must access a lookup service in your own network, and then
    /// restrict <see cref="AllowedHosts"/> to it.
    /// </summary>
    public bool AllowPrivateNetworks { get; set; }

    /// <summary>
    /// Gets or sets the names of the request headers forwarded from the
    /// client to the target host. When null, only <c>Accept-Language</c> is
    /// forwarded. Credentials (<c>Authorization</c>, <c>Cookie</c>, and the
    /// like) and hop-by-hop headers are never forwarded.
    /// </summary>
    public string[]? ForwardedRequestHeaders { get; set; }

    /// <summary>
    /// Gets or sets the request timeout in seconds. Default is 30.
    /// </summary>
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Gets or sets the maximum size of a response in bytes. Default is
    /// 10 MB.
    /// </summary>
    public long MaxResponseBytes { get; set; } = 10 * 1024 * 1024;

    /// <summary>
    /// Gets or sets the maximum number of redirects followed. Default is 3.
    /// </summary>
    public int MaxRedirects { get; set; } = 3;

    /// <summary>
    /// Gets the default forwarded request headers.
    /// </summary>
    public static readonly string[] DefaultForwardedRequestHeaders =
        ["Accept-Language"];

    /// <summary>
    /// Determines whether the specified host is allowed by
    /// <see cref="AllowedHosts"/>.
    /// </summary>
    /// <param name="host">The host.</param>
    /// <returns>True if allowed.</returns>
    public bool IsHostAllowed(string host)
    {
        if (string.IsNullOrEmpty(host)) return false;
        if (AllowedHosts == null || AllowedHosts.Length == 0) return true;

        foreach (string entry in AllowedHosts)
        {
            if (string.IsNullOrWhiteSpace(entry)) continue;
            string allowed = entry.Trim();

            if (allowed.StartsWith("*.", StringComparison.Ordinal))
            {
                // *.domain matches any subdomain of domain
                if (host.EndsWith(allowed[1..], StringComparison.OrdinalIgnoreCase)
                    && host.Length > allowed.Length - 1)
                {
                    return true;
                }
            }
            else if (string.Equals(host, allowed,
                StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }
}
