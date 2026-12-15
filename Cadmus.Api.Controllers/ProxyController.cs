using Cadmus.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Threading;
using System.Threading.Tasks;

namespace Cadmus.Api.Controllers;

/// <summary>
/// Proxy controller, used by the editor to access third-party lookup
/// services (like DBpedia or VIAF) which do not support CORS. This is
/// available only to authenticated users, and uses
/// <see cref="SafeProxyService"/>, which prevents its abuse (e.g. to access
/// internal services or to leak user tokens to third parties); configure
/// it via the <c>Proxy</c> configuration section.
/// </summary>
/// <seealso cref="ControllerBase" />
[ApiController]
[Authorize]
[Route("api/proxy")]
public sealed class ProxyController : ControllerBase
{
    private readonly SafeProxyService _proxy;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProxyController"/> class.
    /// </summary>
    /// <param name="proxy">The proxy service.</param>
    public ProxyController(SafeProxyService proxy)
    {
        _proxy = proxy;
    }

    /// <summary>
    /// Gets the response from the specified URI with optional custom headers.
    /// </summary>
    /// <param name="uri">The URI, e.g.
    /// <c>https://lookup.dbpedia.org/api/search?query=plato&amp;format=json&amp;maxResults=10</c>
    /// or <c>https://viaf.org/viaf/AutoSuggest?query=a</c>.</param>
    /// <param name="accept">Optional Accept header value (defaults to
    /// application/json).</param>
    /// <param name="userAgent">Optional User-Agent header value.</param>
    /// <param name="contentType">Optional Content-Type for the response
    /// (overrides auto-detection; honored only for data types like JSON,
    /// XML, RDF or plain text).</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Response with appropriate content type.</returns>
    [HttpGet]
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(403)]
    [ProducesResponseType(502)]
    [ProducesResponseType(504)]
    [ResponseCache(Duration = 60 * 10,
        VaryByQueryKeys = ["uri", "accept", "userAgent", "contentType"],
        Location = ResponseCacheLocation.Client)]
    public async Task<IActionResult> Get(
        [FromQuery] string uri,
        [FromQuery] string? accept = null,
        [FromQuery] string? userAgent = null,
        [FromQuery] string? contentType = null,
        CancellationToken cancel = default)
    {
        ProxyResult result = await _proxy.GetAsync(uri, accept, userAgent,
            contentType, Request.Headers, cancel);

        if (result.StatusCode == 200)
            return Content(result.Content ?? "",
                result.ContentType ?? "text/plain");

        return StatusCode(result.StatusCode, result.Error);
    }
}
