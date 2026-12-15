using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Cadmus.Api.Security.Test;

public sealed class SafeProxyServiceTest
{
    /// <summary>
    /// A fake handler returning a configurable response for each request.
    /// </summary>
    private sealed class FakeHandler(
        Func<HttpRequestMessage, HttpResponseMessage> respond)
        : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(respond(request));
        }
    }

    private static HttpResponseMessage Ok(string content, string mediaType) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(content, Encoding.UTF8, mediaType)
        };

    private static SafeProxyService Create(FakeHandler handler,
        ProxyOptions? options = null) =>
        new(options ?? new ProxyOptions(), null, handler);

    #region IsValidTarget
    [Theory]
    [InlineData("https://lookup.dbpedia.org/api/search?query=x")]
    [InlineData("http://viaf.org/viaf/AutoSuggest?query=a")]
    [InlineData("https://8.8.8.8/")]
    public void IsValidTarget_Public_True(string uri)
    {
        using SafeProxyService proxy = new(new ProxyOptions());
        Assert.True(proxy.IsValidTarget(new Uri(uri), out _));
    }

    [Theory]
    [InlineData("file:///etc/passwd")]
    [InlineData("ftp://example.org/x")]
    [InlineData("gopher://example.org/x")]
    [InlineData("http://localhost:27017/")]
    [InlineData("http://api.localhost/")]
    [InlineData("http://127.0.0.1:5432/")]
    [InlineData("http://169.254.169.254/latest/meta-data/")]
    [InlineData("http://10.0.0.5/")]
    [InlineData("http://[::1]/")]
    [InlineData("http://[::ffff:127.0.0.1]/")]
    [InlineData("https://user:pass@example.org/")]
    public void IsValidTarget_NotAllowed_False(string uri)
    {
        using SafeProxyService proxy = new(new ProxyOptions());
        Assert.False(proxy.IsValidTarget(new Uri(uri), out string? error));
        Assert.NotNull(error);
    }

    [Fact]
    public void IsValidTarget_PrivateAllowed_True()
    {
        using SafeProxyService proxy = new(new ProxyOptions
        {
            AllowPrivateNetworks = true
        });
        Assert.True(proxy.IsValidTarget(new Uri("http://10.0.0.5/"), out _));
    }

    [Theory]
    [InlineData("https://lookup.dbpedia.org/x", true)]
    [InlineData("https://dbpedia.org/sparql", true)]
    [InlineData("https://LOOKUP.DBPEDIA.ORG/x", true)]
    [InlineData("https://viaf.org/x", true)]
    [InlineData("https://www.viaf.org/x", false)]
    [InlineData("https://evil.org/x", false)]
    [InlineData("https://notdbpedia.org/x", false)]
    public void IsValidTarget_AllowedHosts(string uri, bool expected)
    {
        using SafeProxyService proxy = new(new ProxyOptions
        {
            AllowedHosts = ["*.dbpedia.org", "dbpedia.org", "viaf.org"]
        });
        Assert.Equal(expected, proxy.IsValidTarget(new Uri(uri), out _));
    }
    #endregion

    #region Content type
    [Theory]
    [InlineData("application/json", true)]
    [InlineData("application/sparql-results+json", true)]
    [InlineData("application/ld+json", true)]
    [InlineData("application/rdf+xml", true)]
    [InlineData("text/xml; charset=utf-8", true)]
    [InlineData("text/plain", true)]
    [InlineData("text/html", false)]
    [InlineData("application/xhtml+xml", false)]
    [InlineData("image/svg+xml", false)]
    [InlineData("application/javascript", false)]
    [InlineData("text/javascript", false)]
    [InlineData(null, false)]
    public void IsSafeContentType(string? type, bool expected)
    {
        Assert.Equal(expected, SafeProxyService.IsSafeContentType(type));
    }

    [Theory]
    [InlineData("text/html", "text/html", "application/json", "<b>x</b>",
        "application/json")]
    [InlineData("text/html", "text/html", "text/plain", "<b>x</b>",
        "text/plain")]
    [InlineData(null, "text/html", "application/json", "{\"a\":1}",
        "application/json")]
    [InlineData(null, "application/sparql-results+xml", "*/*", "<x/>",
        "application/sparql-results+xml")]
    [InlineData("text/xml", "application/json", "*/*", "{}", "text/xml")]
    [InlineData(null, "image/svg+xml", "*/*", "<svg/>", "text/plain")]
    public void GetSafeContentType(string? requested, string? upstream,
        string accept, string content, string expected)
    {
        Assert.Equal(expected, SafeProxyService.GetSafeContentType(
            requested, upstream, accept, content));
    }
    #endregion

    #region GetAsync
    [Fact]
    public async Task GetAsync_Ok_ReturnsContent()
    {
        FakeHandler handler = new(_ => Ok("{\"a\":1}", "application/json"));
        using SafeProxyService proxy = Create(handler);

        ProxyResult result = await proxy.GetAsync(
            "https://lookup.dbpedia.org/api/search?query=x",
            cancel: TestContext.Current.CancellationToken);

        Assert.Equal(200, result.StatusCode);
        Assert.Equal("{\"a\":1}", result.Content);
        Assert.Equal("application/json", result.ContentType);
    }

    [Fact]
    public async Task GetAsync_Html_ReturnedAsText()
    {
        FakeHandler handler = new(_ => Ok("<script>alert(1)</script>",
            "text/html"));
        using SafeProxyService proxy = Create(handler);

        ProxyResult result = await proxy.GetAsync("https://evil.org/x",
            accept: "*/*", contentType: "text/html",
            cancel: TestContext.Current.CancellationToken);

        Assert.Equal(200, result.StatusCode);
        Assert.Equal("text/plain", result.ContentType);
    }

    [Fact]
    public async Task GetAsync_CredentialsNotForwarded()
    {
        FakeHandler handler = new(_ => Ok("{}", "application/json"));
        using SafeProxyService proxy = Create(handler);
        HeaderDictionary headers = new()
        {
            ["Authorization"] = "Bearer secret-token",
            ["Cookie"] = "a=b",
            ["X-Custom"] = "x",
            ["Accept-Language"] = "it"
        };

        await proxy.GetAsync("https://lookup.dbpedia.org/x",
            requestHeaders: headers,
            cancel: TestContext.Current.CancellationToken);

        HttpRequestMessage request = Assert.Single(handler.Requests);
        Assert.False(request.Headers.Contains("Authorization"));
        Assert.False(request.Headers.Contains("Cookie"));
        Assert.False(request.Headers.Contains("X-Custom"));
        Assert.True(request.Headers.Contains("Accept-Language"));
        Assert.Equal("application/json",
            Assert.Single(request.Headers.GetValues("Accept")));
    }

    [Fact]
    public async Task GetAsync_ConfiguredHeaderForwardedButNotAuthorization()
    {
        FakeHandler handler = new(_ => Ok("{}", "application/json"));
        using SafeProxyService proxy = Create(handler, new ProxyOptions
        {
            ForwardedRequestHeaders = ["X-Custom", "Authorization"]
        });
        HeaderDictionary headers = new()
        {
            ["Authorization"] = "Bearer secret-token",
            ["X-Custom"] = "x"
        };

        await proxy.GetAsync("https://lookup.dbpedia.org/x",
            requestHeaders: headers,
            cancel: TestContext.Current.CancellationToken);

        HttpRequestMessage request = Assert.Single(handler.Requests);
        Assert.False(request.Headers.Contains("Authorization"));
        Assert.True(request.Headers.Contains("X-Custom"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a uri")]
    [InlineData("/relative")]
    public async Task GetAsync_InvalidUri_400(string? uri)
    {
        FakeHandler handler = new(_ => Ok("{}", "application/json"));
        using SafeProxyService proxy = Create(handler);

        ProxyResult result = await proxy.GetAsync(uri,
            cancel: TestContext.Current.CancellationToken);

        Assert.Equal(400, result.StatusCode);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task GetAsync_PrivateTarget_403()
    {
        FakeHandler handler = new(_ => Ok("{}", "application/json"));
        using SafeProxyService proxy = Create(handler);

        ProxyResult result = await proxy.GetAsync(
            "http://169.254.169.254/latest/meta-data/",
            cancel: TestContext.Current.CancellationToken);

        Assert.Equal(403, result.StatusCode);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task GetAsync_RedirectToPrivate_403()
    {
        FakeHandler handler = new(_ =>
        {
            HttpResponseMessage r = new(HttpStatusCode.Found);
            r.Headers.Location = new Uri("http://127.0.0.1:27017/");
            return r;
        });
        using SafeProxyService proxy = Create(handler);

        ProxyResult result = await proxy.GetAsync("https://evil.org/x",
            cancel: TestContext.Current.CancellationToken);

        Assert.Equal(403, result.StatusCode);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task GetAsync_RedirectToNotAllowedHost_403()
    {
        FakeHandler handler = new(_ =>
        {
            HttpResponseMessage r = new(HttpStatusCode.MovedPermanently);
            r.Headers.Location = new Uri("https://evil.org/");
            return r;
        });
        using SafeProxyService proxy = Create(handler, new ProxyOptions
        {
            AllowedHosts = ["viaf.org"]
        });

        ProxyResult result = await proxy.GetAsync("https://viaf.org/x",
            cancel: TestContext.Current.CancellationToken);

        Assert.Equal(403, result.StatusCode);
    }

    [Fact]
    public async Task GetAsync_RelativeRedirect_Followed()
    {
        FakeHandler handler = new(req =>
        {
            if (req.RequestUri!.AbsolutePath == "/new")
                return Ok("{}", "application/json");
            HttpResponseMessage r = new(HttpStatusCode.TemporaryRedirect);
            r.Headers.Location = new Uri("/new", UriKind.Relative);
            return r;
        });
        using SafeProxyService proxy = Create(handler);

        ProxyResult result = await proxy.GetAsync("https://viaf.org/old",
            cancel: TestContext.Current.CancellationToken);

        Assert.Equal(200, result.StatusCode);
        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal("https://viaf.org/new",
            handler.Requests[1].RequestUri!.ToString());
    }

    [Fact]
    public async Task GetAsync_TooManyRedirects_502()
    {
        FakeHandler handler = new(_ =>
        {
            HttpResponseMessage r = new(HttpStatusCode.Found);
            r.Headers.Location = new Uri("https://viaf.org/loop");
            return r;
        });
        using SafeProxyService proxy = Create(handler,
            new ProxyOptions { MaxRedirects = 2 });

        ProxyResult result = await proxy.GetAsync("https://viaf.org/loop",
            cancel: TestContext.Current.CancellationToken);

        Assert.Equal(502, result.StatusCode);
        Assert.Equal(3, handler.Requests.Count);
    }

    [Fact]
    public async Task GetAsync_UpstreamError_StatusReturned()
    {
        FakeHandler handler = new(_ => new HttpResponseMessage(
            HttpStatusCode.NotFound));
        using SafeProxyService proxy = Create(handler);

        ProxyResult result = await proxy.GetAsync("https://viaf.org/x",
            cancel: TestContext.Current.CancellationToken);

        Assert.Equal(404, result.StatusCode);
        Assert.Null(result.Content);
    }

    [Fact]
    public async Task GetAsync_Failure_502WithoutDetails()
    {
        FakeHandler handler = new(_ => throw new HttpRequestException(
            "Connection refused (internal-host:1234)"));
        using SafeProxyService proxy = Create(handler);

        ProxyResult result = await proxy.GetAsync("https://viaf.org/x",
            cancel: TestContext.Current.CancellationToken);

        Assert.Equal(502, result.StatusCode);
        Assert.DoesNotContain("internal-host", result.Error);
    }

    [Fact]
    public async Task GetAsync_NameResolvingToPrivate_403()
    {
        // the machine name passes the URI check (it is neither localhost nor
        // an IP literal), but usually resolves to private or loopback
        // addresses: the real handler must refuse to connect to them
        string host = Dns.GetHostName();
        IPAddress[] addresses = await Dns.GetHostAddressesAsync(host,
            TestContext.Current.CancellationToken);
        if (addresses.Length == 0
            || Array.Exists(addresses, NetworkGuard.IsPublicAddress))
        {
            Assert.Skip("The machine name resolves to public addresses");
        }
        using SafeProxyService proxy = new(new ProxyOptions());

        ProxyResult result = await proxy.GetAsync($"http://{host}/",
            cancel: TestContext.Current.CancellationToken);

        Assert.Equal(403, result.StatusCode);
    }

    [Theory]
    [InlineData("localhost")]
    [InlineData("127.0.0.1")]
    [InlineData("169.254.169.254")]
    [InlineData("::1")]
    public async Task ResolveAllowedAddresses_NonPublic_Throws(string host)
    {
        await Assert.ThrowsAsync<ProxyDestinationException>(() =>
            SafeProxyService.ResolveAllowedAddressesAsync(host, false,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ResolveAllowedAddresses_NonPublicAllowed_Returned()
    {
        IPAddress[] addresses = await SafeProxyService
            .ResolveAllowedAddressesAsync("127.0.0.1", true,
                TestContext.Current.CancellationToken);

        Assert.Equal(IPAddress.Loopback, Assert.Single(addresses));
    }

    [Fact]
    public async Task ResolveAllowedAddresses_Public_Returned()
    {
        IPAddress[] addresses = await SafeProxyService
            .ResolveAllowedAddressesAsync("8.8.8.8", false,
                TestContext.Current.CancellationToken);

        Assert.Equal(IPAddress.Parse("8.8.8.8"), Assert.Single(addresses));
    }

    [Fact]
    public async Task GetAsync_LocalhostName_403()
    {
        using SafeProxyService proxy = new(new ProxyOptions());

        ProxyResult result = await proxy.GetAsync("http://localhost/",
            cancel: TestContext.Current.CancellationToken);

        Assert.Equal(403, result.StatusCode);
    }
    #endregion
}
