namespace Cadmus.Api.Security;

/// <summary>
/// Options for the security headers added to every API response by
/// <see cref="SecurityHeadersMiddleware"/>. They are read from the
/// <c>SecurityHeaders</c> configuration section; in Docker, set them via
/// environment variables like <c>SECURITYHEADERS__FRAMEOPTIONS</c>.
/// Each header value can be overridden; an empty value omits the header.
/// A header is never added when the response already has it (e.g. because
/// it was set by an endpoint).
/// </summary>
public sealed class SecurityHeadersOptions
{
    /// <summary>
    /// The default configuration section name.
    /// </summary>
    public const string SectionName = "SecurityHeaders";

    /// <summary>
    /// The default content security policy for API responses: as API
    /// responses are data, not documents, they need no resources at all,
    /// and must never be framed.
    /// </summary>
    public const string DefaultContentSecurityPolicy =
        "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; " +
        "form-action 'none'";

    /// <summary>
    /// The default content security policy for the API documentation
    /// pages (Scalar and OpenAPI). These are HTML pages loading scripts,
    /// styles and fonts, so here the policy only prevents framing and
    /// plugins.
    /// </summary>
    public const string DefaultDocsContentSecurityPolicy =
        "frame-ancestors 'none'; object-src 'none'; base-uri 'self'";

    /// <summary>
    /// The default permissions policy: the API needs no browser feature.
    /// </summary>
    public const string DefaultPermissionsPolicy =
        "accelerometer=(), autoplay=(), camera=(), display-capture=(), " +
        "encrypted-media=(), fullscreen=(), geolocation=(), gyroscope=(), " +
        "magnetometer=(), microphone=(), midi=(), payment=(), " +
        "picture-in-picture=(), publickey-credentials-get=(), " +
        "screen-wake-lock=(), sync-xhr=(), usb=(), xr-spatial-tracking=()";

    /// <summary>
    /// The default paths of the API documentation pages.
    /// </summary>
    public static readonly string[] DefaultDocsPaths = ["/scalar", "/openapi"];

    /// <summary>
    /// Gets or sets a value indicating whether security headers are disabled
    /// (e.g. because they are all set by a reverse proxy).
    /// </summary>
    public bool IsDisabled { get; set; }

    /// <summary>
    /// Gets or sets the <c>X-Content-Type-Options</c> header value.
    /// </summary>
    public string? ContentTypeOptions { get; set; } = "nosniff";

    /// <summary>
    /// Gets or sets the <c>X-Frame-Options</c> header value. This is
    /// superseded by CSP <c>frame-ancestors</c> in modern browsers, but
    /// still honored by older ones.
    /// </summary>
    public string? FrameOptions { get; set; } = "DENY";

    /// <summary>
    /// Gets or sets the <c>Content-Security-Policy</c> header value for
    /// all the responses except the documentation pages.
    /// </summary>
    public string? ContentSecurityPolicy { get; set; } =
        DefaultContentSecurityPolicy;

    /// <summary>
    /// Gets or sets the <c>Content-Security-Policy</c> header value for
    /// the documentation pages (see <see cref="DocsPaths"/>).
    /// </summary>
    public string? DocsContentSecurityPolicy { get; set; } =
        DefaultDocsContentSecurityPolicy;

    /// <summary>
    /// Gets or sets the paths of the documentation pages, which get
    /// <see cref="DocsContentSecurityPolicy"/>. When null,
    /// <see cref="DefaultDocsPaths"/> are used.
    /// </summary>
    public string[]? DocsPaths { get; set; }

    /// <summary>
    /// Gets or sets the <c>Referrer-Policy</c> header value.
    /// </summary>
    public string? ReferrerPolicy { get; set; } = "no-referrer";

    /// <summary>
    /// Gets or sets the <c>Permissions-Policy</c> header value.
    /// </summary>
    public string? PermissionsPolicy { get; set; } = DefaultPermissionsPolicy;

    /// <summary>
    /// Gets or sets the <c>X-Permitted-Cross-Domain-Policies</c> header
    /// value.
    /// </summary>
    public string? PermittedCrossDomainPolicies { get; set; } = "none";

    /// <summary>
    /// Gets or sets the <c>Cross-Origin-Opener-Policy</c> header value.
    /// </summary>
    public string? CrossOriginOpenerPolicy { get; set; } = "same-origin";

    /// <summary>
    /// Gets or sets the <c>Cache-Control</c> header value, added only to
    /// responses which do not set their own caching policy. The default
    /// <c>no-store</c> prevents browsers and shared caches from storing
    /// (possibly sensitive) API data.
    /// </summary>
    public string? CacheControl { get; set; } = "no-store";

    /// <summary>
    /// Gets the effective documentation paths.
    /// </summary>
    /// <returns>Paths.</returns>
    public string[] GetDocsPaths() =>
        DocsPaths?.Length > 0 ? DocsPaths : DefaultDocsPaths;
}
