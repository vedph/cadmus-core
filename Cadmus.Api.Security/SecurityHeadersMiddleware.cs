using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;
using System;
using System.Threading.Tasks;

namespace Cadmus.Api.Security;

/// <summary>
/// Middleware adding security headers to every response, as configured by
/// <see cref="SecurityHeadersOptions"/>. Headers are added just before the
/// response starts, so that they are present in all the responses, including
/// errors, and so that the headers set by endpoints (e.g. a caching policy)
/// take precedence.
/// </summary>
public sealed class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;
    private readonly SecurityHeadersOptions _options;
    private readonly string[] _docsPaths;

    /// <summary>
    /// Initializes a new instance of the <see cref="SecurityHeadersMiddleware"/>
    /// class.
    /// </summary>
    /// <param name="next">The next middleware.</param>
    /// <param name="options">The options.</param>
    /// <exception cref="ArgumentNullException">next or options</exception>
    public SecurityHeadersMiddleware(RequestDelegate next,
        SecurityHeadersOptions options)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _docsPaths = options.GetDocsPaths();
    }

    private static void SetIfMissing(IHeaderDictionary headers, string name,
        string? value)
    {
        if (!string.IsNullOrWhiteSpace(value) && !headers.ContainsKey(name))
            headers[name] = value;
    }

    /// <summary>
    /// Determines whether the specified path is a documentation page path.
    /// </summary>
    /// <param name="path">The request path.</param>
    /// <param name="docsPaths">The documentation paths.</param>
    /// <returns>True if documentation.</returns>
    public static bool IsDocsPath(PathString path, string[] docsPaths)
    {
        foreach (string docsPath in docsPaths)
        {
            if (path.StartsWithSegments(docsPath,
                StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Applies the security headers to the response of the specified context.
    /// </summary>
    /// <param name="context">The HTTP context.</param>
    /// <param name="options">The options.</param>
    /// <param name="docsPaths">The documentation pages paths.</param>
    /// <exception cref="ArgumentNullException">context or options</exception>
    public static void ApplyHeaders(HttpContext context,
        SecurityHeadersOptions options, string[] docsPaths)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(options);

        IHeaderDictionary headers = context.Response.Headers;

        SetIfMissing(headers, HeaderNames.XContentTypeOptions,
            options.ContentTypeOptions);
        SetIfMissing(headers, HeaderNames.XFrameOptions, options.FrameOptions);
        SetIfMissing(headers, HeaderNames.ContentSecurityPolicy,
            IsDocsPath(context.Request.Path, docsPaths)
                ? options.DocsContentSecurityPolicy
                : options.ContentSecurityPolicy);
        SetIfMissing(headers, "Referrer-Policy", options.ReferrerPolicy);
        SetIfMissing(headers, "Permissions-Policy", options.PermissionsPolicy);
        SetIfMissing(headers, "X-Permitted-Cross-Domain-Policies",
            options.PermittedCrossDomainPolicies);
        SetIfMissing(headers, "Cross-Origin-Opener-Policy",
            options.CrossOriginOpenerPolicy);
        SetIfMissing(headers, HeaderNames.CacheControl, options.CacheControl);
    }

    /// <summary>
    /// Invokes the middleware.
    /// </summary>
    /// <param name="context">The HTTP context.</param>
    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            ApplyHeaders(context, _options, _docsPaths);
            return Task.CompletedTask;
        });
        return _next(context);
    }
}
