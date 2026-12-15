using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Cadmus.Api.Security;

/// <summary>
/// The result of a <see cref="SafeProxyService"/> request.
/// </summary>
public sealed class ProxyResult
{
    /// <summary>
    /// Gets the HTTP status code to return to the client.
    /// </summary>
    public int StatusCode { get; init; }

    /// <summary>
    /// Gets the content to return to the client, if any.
    /// </summary>
    public string? Content { get; init; }

    /// <summary>
    /// Gets the content type of <see cref="Content"/>. This is always a
    /// data type (JSON, XML, RDF, CSV, plain text), never a type which
    /// browsers might render as an active document (like HTML or SVG).
    /// </summary>
    public string? ContentType { get; init; }

    /// <summary>
    /// Gets a generic error message for the client, if any.
    /// </summary>
    public string? Error { get; init; }

    /// <summary>
    /// Returns a string that represents this instance.
    /// </summary>
    public override string ToString() =>
        $"{StatusCode} {ContentType} {Error}".TrimEnd();
}

/// <summary>
/// Exception thrown when a proxy destination is not allowed.
/// </summary>
public sealed class ProxyDestinationException : Exception
{
    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="ProxyDestinationException"/> class.
    /// </summary>
    /// <param name="message">The message.</param>
    public ProxyDestinationException(string message) : base(message)
    {
    }
}

/// <summary>
/// A hardened HTTP GET proxy, used by API proxy endpoints to let web
/// clients access third-party lookup services (like DBpedia or VIAF) which
/// do not support CORS. To prevent its abuse, this proxy:
/// <list type="bullet">
/// <item>accepts only absolute <c>http</c> and <c>https</c> URIs without
/// credentials;</item>
/// <item>accesses only public hosts, unless
/// <see cref="ProxyOptions.AllowPrivateNetworks"/> is true: this is checked
/// on the address actually connected to, so that it cannot be evaded via DNS
/// (e.g. a public name resolving to a private address) or redirects;</item>
/// <item>optionally accesses only the hosts listed in
/// <see cref="ProxyOptions.AllowedHosts"/>, also when following redirects;
/// </item>
/// <item>never forwards client credentials (e.g. the <c>Authorization</c>
/// header with the user's token, or cookies) to the target host, nor copies
/// the target response headers (e.g. <c>Set-Cookie</c>) to the client;</item>
/// <item>returns only data content types, never types like HTML which
/// browsers would render as documents from the API origin;</item>
/// <item>limits the response size and time, and does not disclose internal
/// error details to clients.</item>
/// </list>
/// </summary>
public sealed class SafeProxyService : IDisposable
{
    /// <summary>
    /// The default User-Agent header value.
    /// </summary>
    public const string DefaultUserAgent = "CadmusAPI/1.0 (Proxy)";

    // request headers never forwarded, whatever the configuration
    private static readonly HashSet<string> _blockedRequestHeaders =
        new(StringComparer.OrdinalIgnoreCase)
    {
        "Authorization", "Cookie", "Proxy-Authorization", "Proxy-Authenticate",
        "Host", "Connection", "Keep-Alive", "Transfer-Encoding", "Upgrade",
        "Proxy-Connection", "TE", "Trailer", "Trailers", "Content-Length",
        "Content-Type", "Accept", "User-Agent", "Origin", "Referer",
        "Forwarded", "X-Forwarded-For", "X-Forwarded-Proto",
        "X-Forwarded-Host", "X-Real-IP", "X-Api-Key", "X-Auth-Token",
        "X-CSRF-Token", "X-XSRF-Token"
    };

    // data content types which can be returned as they are
    private static readonly HashSet<string> _safeContentTypes =
        new(StringComparer.OrdinalIgnoreCase)
    {
        "application/json", "application/xml", "text/xml",
        "application/rdf+xml", "text/turtle", "application/n-triples",
        "application/n-quads", "application/trig", "text/n3",
        "text/csv", "text/tab-separated-values", "text/plain"
    };

    private readonly ProxyOptions _options;
    private readonly ILogger _logger;
    private readonly HttpClient _client;
    private readonly string[] _forwardedHeaders;

    /// <summary>
    /// Initializes a new instance of the <see cref="SafeProxyService"/> class.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <param name="logger">The optional logger.</param>
    /// <exception cref="ArgumentNullException">options</exception>
    public SafeProxyService(ProxyOptions options, ILogger? logger = null)
        : this(options, logger, null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SafeProxyService"/> class
    /// with the specified message handler. This is used for testing, and
    /// bypasses the connection-level address check.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="handler">The handler, or null to use the default one.
    /// </param>
    internal SafeProxyService(ProxyOptions options, ILogger? logger,
        HttpMessageHandler? handler)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? NullLogger.Instance;
        _forwardedHeaders = [.. (options.ForwardedRequestHeaders
            ?? ProxyOptions.DefaultForwardedRequestHeaders)
            .Where(h => !string.IsNullOrWhiteSpace(h)
                && !_blockedRequestHeaders.Contains(h.Trim()))
            .Select(h => h.Trim())];

        _client = new HttpClient(handler ?? CreateHandler(options), true)
        {
            Timeout = TimeSpan.FromSeconds(
                options.TimeoutSeconds > 0 ? options.TimeoutSeconds : 30),
            MaxResponseContentBufferSize = options.MaxResponseBytes > 0
                ? options.MaxResponseBytes
                : 10 * 1024 * 1024
        };
    }

    private static SocketsHttpHandler CreateHandler(ProxyOptions options)
    {
        SocketsHttpHandler handler = new()
        {
            // redirects are followed manually, validating each target
            AllowAutoRedirect = false,
            // connect directly, so that the address check is meaningful
            UseProxy = false,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.All,
            ConnectTimeout = TimeSpan.FromSeconds(10),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        };

        // check the address actually connected to, so that DNS cannot be
        // used to evade the check (including DNS rebinding)
        bool allowPrivate = options.AllowPrivateNetworks;
        handler.ConnectCallback = async (context, cancel) =>
        {
            IPAddress[] allowed = await ResolveAllowedAddressesAsync(
                context.DnsEndPoint.Host, allowPrivate, cancel)
                .ConfigureAwait(false);

            Exception? lastError = null;
            foreach (IPAddress address in allowed)
            {
                Socket socket = new(SocketType.Stream, ProtocolType.Tcp)
                {
                    NoDelay = true
                };
                try
                {
                    await socket.ConnectAsync(
                        new IPEndPoint(address, context.DnsEndPoint.Port),
                        cancel).ConfigureAwait(false);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch (Exception ex) when (ex is SocketException
                    or OperationCanceledException)
                {
                    socket.Dispose();
                    lastError = ex;
                    if (ex is OperationCanceledException) throw;
                }
            }
            throw lastError!;
        };

        return handler;
    }

    /// <summary>
    /// Resolves the specified host into the addresses which can be connected
    /// to, i.e. only public addresses unless <paramref name="allowPrivate"/>
    /// is true.
    /// </summary>
    /// <param name="host">The host name or address.</param>
    /// <param name="allowPrivate">True to allow non-public addresses.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>The addresses.</returns>
    /// <exception cref="ProxyDestinationException">No address allowed.
    /// </exception>
    internal static async Task<IPAddress[]> ResolveAllowedAddressesAsync(
        string host, bool allowPrivate, CancellationToken cancel)
    {
        IPAddress[] addresses = await Dns.GetHostAddressesAsync(host, cancel)
            .ConfigureAwait(false);

        IPAddress[] allowed = allowPrivate
            ? addresses
            : [.. addresses.Where(NetworkGuard.IsPublicAddress)];
        if (allowed.Length == 0)
        {
            throw new ProxyDestinationException(
                $"Destination not allowed: {host}");
        }
        return allowed;
    }

    /// <summary>
    /// Validates the specified target URI.
    /// </summary>
    /// <param name="uri">The URI.</param>
    /// <param name="error">The error message, if any.</param>
    /// <returns>True if valid.</returns>
    public bool IsValidTarget(Uri uri, out string? error)
    {
        ArgumentNullException.ThrowIfNull(uri);

        if (!uri.IsAbsoluteUri
            || (uri.Scheme != Uri.UriSchemeHttp
                && uri.Scheme != Uri.UriSchemeHttps))
        {
            error = "Only absolute http and https URIs are allowed";
            return false;
        }
        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            error = "URIs with credentials are not allowed";
            return false;
        }

        string host = uri.IdnHost;
        if (!_options.IsHostAllowed(host))
        {
            error = "Host not allowed";
            return false;
        }

        if (!_options.AllowPrivateNetworks)
        {
            // fail early for literal addresses and localhost; any other host
            // is checked when connecting to it
            if (uri.IsLoopback
                || (IPAddress.TryParse(uri.DnsSafeHost, out IPAddress? address)
                    && !NetworkGuard.IsPublicAddress(address))
                || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase))
            {
                error = "Host not allowed";
                return false;
            }
        }

        error = null;
        return true;
    }

    private static bool IsRedirect(HttpStatusCode code) => code is
        HttpStatusCode.MovedPermanently or HttpStatusCode.Found
        or HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect
        or HttpStatusCode.PermanentRedirect;

    /// <summary>
    /// Determines whether the specified content type is a data type safe to
    /// be returned to the client, i.e. a type which browsers do not render
    /// as an active document from the API origin.
    /// </summary>
    /// <param name="mediaType">The media type, without parameters.</param>
    /// <returns>True if safe.</returns>
    public static bool IsSafeContentType(string? mediaType)
    {
        if (string.IsNullOrWhiteSpace(mediaType)) return false;
        string type = mediaType.Split(';')[0].Trim();

        if (_safeContentTypes.Contains(type)) return true;

        // application/*+json, application/*+xml (e.g. sparql-results+json,
        // ld+json, geo+json), except for XHTML which is rendered as HTML
        return type.StartsWith("application/", StringComparison.OrdinalIgnoreCase)
            && (type.EndsWith("+json", StringComparison.OrdinalIgnoreCase)
                || (type.EndsWith("+xml", StringComparison.OrdinalIgnoreCase)
                    && !type.Equals("application/xhtml+xml",
                        StringComparison.OrdinalIgnoreCase)));
    }

    private static bool LooksLikeJson(string content)
    {
        if (string.IsNullOrWhiteSpace(content)) return false;
        string s = content.Trim();
        return (s.StartsWith('{') && s.EndsWith('}'))
            || (s.StartsWith('[') && s.EndsWith(']'));
    }

    /// <summary>
    /// Gets the content type to return to the client. This is
    /// <paramref name="requested"/> when it is a safe type; else the type
    /// of the target response when safe; else <c>application/json</c> when
    /// the content looks like JSON or JSON was requested; else
    /// <c>text/plain</c>.
    /// </summary>
    /// <param name="requested">The content type requested by the client.
    /// </param>
    /// <param name="upstream">The content type of the target response.
    /// </param>
    /// <param name="accept">The Accept header sent to the target.</param>
    /// <param name="content">The content.</param>
    /// <returns>Content type.</returns>
    public static string GetSafeContentType(string? requested,
        string? upstream, string accept, string content)
    {
        if (IsSafeContentType(requested)) return requested!.Trim();

        if (!string.IsNullOrEmpty(upstream))
        {
            if (upstream.Contains("json", StringComparison.OrdinalIgnoreCase))
                return "application/json";
            if (IsSafeContentType(upstream)) return upstream;
        }

        if (LooksLikeJson(content)
            || accept.Contains("json", StringComparison.OrdinalIgnoreCase))
        {
            return "application/json";
        }
        return "text/plain";
    }

    private static bool IsDestinationError(Exception ex)
    {
        for (Exception? e = ex; e != null; e = e.InnerException)
        {
            if (e is ProxyDestinationException) return true;
        }
        return false;
    }

    /// <summary>
    /// Gets the resource at the specified URI.
    /// </summary>
    /// <param name="uri">The target URI.</param>
    /// <param name="accept">The Accept header to send (default is
    /// <c>application/json</c>).</param>
    /// <param name="userAgent">The User-Agent header to send (default is
    /// <see cref="DefaultUserAgent"/>).</param>
    /// <param name="contentType">The content type to return, overriding
    /// auto-detection; this is honored only for safe data types.</param>
    /// <param name="requestHeaders">The client request headers. Only the
    /// headers listed in <see cref="ProxyOptions.ForwardedRequestHeaders"/>
    /// are forwarded.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Result.</returns>
    public async Task<ProxyResult> GetAsync(string? uri,
        string? accept = null,
        string? userAgent = null,
        string? contentType = null,
        IHeaderDictionary? requestHeaders = null,
        CancellationToken cancel = default)
    {
        if (string.IsNullOrWhiteSpace(uri))
        {
            return new ProxyResult { StatusCode = 400,
                Error = "URI parameter is required" };
        }
        if (!Uri.TryCreate(uri, UriKind.Absolute, out Uri? target))
        {
            return new ProxyResult { StatusCode = 400,
                Error = "Invalid URI format" };
        }

        string acceptHeader = string.IsNullOrWhiteSpace(accept)
            ? "application/json" : accept;

        try
        {
            for (int redirects = 0; ; redirects++)
            {
                if (!IsValidTarget(target, out string? error))
                {
                    _logger.LogWarning("Proxy request to {Uri} refused: {Error}",
                        target, error);
                    return new ProxyResult { StatusCode = 403, Error = error };
                }

                using HttpRequestMessage request = new(HttpMethod.Get, target);
                request.Headers.TryAddWithoutValidation("Accept", acceptHeader);
                request.Headers.TryAddWithoutValidation("User-Agent",
                    string.IsNullOrWhiteSpace(userAgent)
                        ? DefaultUserAgent : userAgent);
                if (requestHeaders != null)
                {
                    foreach (string name in _forwardedHeaders)
                    {
                        if (requestHeaders.TryGetValue(name, out var values))
                        {
                            request.Headers.TryAddWithoutValidation(name,
                                values.AsEnumerable());
                        }
                    }
                }

                using HttpResponseMessage response = await _client.SendAsync(
                    request, cancel).ConfigureAwait(false);

                if (IsRedirect(response.StatusCode))
                {
                    Uri? location = response.Headers.Location;
                    if (location == null || redirects >= _options.MaxRedirects)
                    {
                        return new ProxyResult { StatusCode = 502,
                            Error = "Bad gateway: too many or invalid redirects" };
                    }
                    target = location.IsAbsoluteUri
                        ? location : new Uri(target, location);
                    continue;
                }

                if (!response.IsSuccessStatusCode)
                {
                    return new ProxyResult
                    {
                        StatusCode = (int)response.StatusCode,
                        Error = response.ReasonPhrase
                    };
                }

                string content = await response.Content.ReadAsStringAsync(
                    cancel).ConfigureAwait(false);
                return new ProxyResult
                {
                    StatusCode = 200,
                    Content = content,
                    ContentType = GetSafeContentType(contentType,
                        response.Content.Headers.ContentType?.MediaType,
                        acceptHeader, content)
                };
            }
        }
        catch (Exception ex) when (IsDestinationError(ex))
        {
            _logger.LogWarning("Proxy request to {Uri} refused: {Error}",
                target, ex.Message);
            return new ProxyResult { StatusCode = 403,
                Error = "Host not allowed" };
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
        {
            _logger.LogWarning("Proxy request to {Uri} timed out", target);
            return new ProxyResult { StatusCode = 504,
                Error = "Gateway timeout" };
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Proxy request to {Uri} failed", target);
            return new ProxyResult { StatusCode = 502, Error = "Bad gateway" };
        }
    }

    /// <summary>
    /// Disposes this service.
    /// </summary>
    public void Dispose() => _client.Dispose();
}
