using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;

namespace Cadmus.Api.Security;

/// <summary>
/// Security configuration for Cadmus APIs. This provides the services and
/// middleware for HTTPS (HSTS and redirection), security headers, CORS,
/// reverse proxies (forwarded headers), error handling, and the safe proxy.
/// All the settings are read from configuration, so that they can be set
/// via environment variables in Docker.
/// </summary>
public static class SecurityConfigurator
{
    /// <summary>
    /// The name of the CORS policy.
    /// </summary>
    public const string CorsPolicyName = "CorsPolicy";

    /// <summary>
    /// The private networks trusted by default as reverse proxies when the
    /// <c>ForwardedHeaders</c> configuration section is not present.
    /// </summary>
    public static readonly string[] DefaultKnownNetworks =
        ["10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "fc00::/7"];

    private const string LOGGER_NAME = "Cadmus.Api.Security";

    private static ILogger GetLogger(IApplicationBuilder app) =>
        app.ApplicationServices.GetService<ILoggerFactory>()?
            .CreateLogger(LOGGER_NAME) ?? NullLogger.Instance;

    #region Services
    /// <summary>
    /// Adds the security services: this removes the <c>Server</c> response
    /// header, configures HSTS and HTTPS redirection from the <c>Server</c>
    /// configuration section, and registers <see cref="SafeProxyService"/>
    /// configured from the <c>Proxy</c> section.
    /// <para><c>Server</c> settings: <c>HstsMaxAgeDays</c> (default 365),
    /// <c>HstsIncludeSubDomains</c> (default false), <c>HstsPreload</c>
    /// (default false), <c>HttpsPort</c> (the public HTTPS port used for
    /// redirection; when not set, ASP.NET uses <c>ASPNETCORE_HTTPS_PORT</c>
    /// or the server address).</para>
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="config">The configuration.</param>
    /// <returns>Services.</returns>
    /// <exception cref="ArgumentNullException">services or config</exception>
    public static IServiceCollection AddCadmusSecurity(
        this IServiceCollection services, IConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(config);

        // do not disclose the server software
        services.Configure<KestrelServerOptions>(
            options => options.AddServerHeader = false);

        IConfigurationSection server = config.GetSection("Server");
        services.AddHsts(options =>
        {
            int days = server.GetValue("HstsMaxAgeDays", 365);
            options.MaxAge = TimeSpan.FromDays(days > 0 ? days : 365);
            options.IncludeSubDomains =
                server.GetValue("HstsIncludeSubDomains", false);
            options.Preload = server.GetValue("HstsPreload", false);
        });
        int? httpsPort = server.GetValue<int?>("HttpsPort");
        if (httpsPort > 0)
        {
            services.AddHttpsRedirection(
                options => options.HttpsPort = httpsPort);
        }

        // safe proxy
        services.TryAddSingleton(provider => new SafeProxyService(
            GetProxyOptions(config),
            provider.GetService<ILoggerFactory>()?
                .CreateLogger<SafeProxyService>()));

        return services;
    }

    /// <summary>
    /// Gets the proxy options from the <c>Proxy</c> configuration section.
    /// </summary>
    /// <param name="config">The configuration.</param>
    /// <returns>Options.</returns>
    /// <exception cref="ArgumentNullException">config</exception>
    public static ProxyOptions GetProxyOptions(IConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return config.GetSection(ProxyOptions.SectionName)
            .Get<ProxyOptions>() ?? new ProxyOptions();
    }

    /// <summary>
    /// Gets the security headers options from the <c>SecurityHeaders</c>
    /// configuration section.
    /// </summary>
    /// <param name="config">The configuration.</param>
    /// <returns>Options.</returns>
    /// <exception cref="ArgumentNullException">config</exception>
    public static SecurityHeadersOptions GetSecurityHeadersOptions(
        IConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return config.GetSection(SecurityHeadersOptions.SectionName)
            .Get<SecurityHeadersOptions>() ?? new SecurityHeadersOptions();
    }
    #endregion

    #region CORS
    /// <summary>
    /// Gets the allowed CORS origins from the <c>AllowedOrigins</c>
    /// configuration section. If no origins are defined, the default is
    /// <c>http://localhost:4200</c>. Origins are trimmed, and any trailing
    /// slash is removed, because an origin has no path (so that
    /// <c>https://example.org/</c> is equal to <c>https://example.org</c>).
    /// </summary>
    /// <param name="config">The configuration.</param>
    /// <returns>Origins.</returns>
    /// <exception cref="ArgumentNullException">config</exception>
    public static string[] GetAllowedOrigins(IConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(config);

        IConfigurationSection section = config.GetSection("AllowedOrigins");
        if (!section.Exists()) return ["http://localhost:4200"];

        return [.. section.AsEnumerable()
            .Where(p => !string.IsNullOrWhiteSpace(p.Value))
            .Select(p => p.Value!.Trim().TrimEnd('/'))
            .Where(s => s.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>
    /// Adds the CORS policy named <see cref="CorsPolicyName"/>, allowing
    /// the origins got from <see cref="GetAllowedOrigins"/>. If an origin is
    /// <c>*</c>, any origin is allowed, but without credentials, as the CORS
    /// protocol forbids combining a wildcard origin with credentials.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="config">The configuration.</param>
    /// <returns>Services.</returns>
    /// <exception cref="ArgumentNullException">services or config</exception>
    public static IServiceCollection AddCadmusCors(
        this IServiceCollection services, IConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(services);

        string[] origins = GetAllowedOrigins(config);
        bool anyOrigin = origins.Contains("*");

        services.AddCors(o => o.AddPolicy(CorsPolicyName, builder =>
        {
            builder.AllowAnyMethod().AllowAnyHeader();

            if (anyOrigin)
            {
                builder.AllowAnyOrigin();
            }
            else
            {
                // https://github.com/aspnet/SignalR/issues/2110 for AllowCredentials
                builder.AllowCredentials().WithOrigins(origins);
            }
        }));
        return services;
    }
    #endregion

    #region Forwarded headers
    /// <summary>
    /// Gets the forwarded headers options for use with a reverse proxy,
    /// from the <c>ForwardedHeaders</c> configuration section.
    /// This lets the API (and its rate limiter) see the client's IP address
    /// and the original scheme (e.g. https) rather than the proxy's ones.
    /// The <c>X-Forwarded-*</c> headers are honored only when the request
    /// comes from a trusted proxy, i.e. (besides localhost, which is always
    /// trusted) one of the proxies listed in <c>KnownProxies</c>
    /// (IP addresses) or belonging to the networks listed in
    /// <c>KnownNetworks</c> (CIDR, e.g. <c>172.16.0.0/12</c>). When the
    /// section is not present at all, the private networks
    /// (<see cref="DefaultKnownNetworks"/>) are trusted, which covers a
    /// dockerized proxy on a Docker network.
    /// Setting <c>TrustAllProxies</c> to true trusts any sender: use it only
    /// when the API port cannot be reached except via the proxy, as otherwise
    /// anyone can fake its IP address. <c>ForwardLimit</c> (default 1) is the
    /// number of proxies in front of the API.
    /// </summary>
    /// <param name="config">The configuration.</param>
    /// <param name="logger">The optional logger.</param>
    /// <returns>Options.</returns>
    /// <exception cref="ArgumentNullException">config</exception>
    public static ForwardedHeadersOptions GetForwardedHeadersOptions(
        IConfiguration config, ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        logger ??= NullLogger.Instance;

        IConfigurationSection section = config.GetSection("ForwardedHeaders");

        ForwardedHeadersOptions options = new()
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor
                | ForwardedHeaders.XForwardedProto,
            ForwardLimit = Math.Max(1, section.GetValue("ForwardLimit", 1))
        };

        if (section.GetValue("TrustAllProxies", false))
        {
            logger.LogWarning("Forwarded headers: trusting all proxies");
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
            return options;
        }

        string[] proxies = section.GetSection("KnownProxies")
            .Get<string[]>() ?? [];
        string[] networks = section.Exists()
            ? section.GetSection("KnownNetworks").Get<string[]>() ?? []
            : DefaultKnownNetworks;

        foreach (string proxy in proxies)
        {
            if (IPAddress.TryParse(proxy, out IPAddress? address))
                options.KnownProxies.Add(address);
            else
                logger.LogWarning("Invalid known proxy address: {Proxy}", proxy);
        }
        foreach (string network in networks)
        {
            if (System.Net.IPNetwork.TryParse(network,
                out System.Net.IPNetwork net))
            {
                options.KnownIPNetworks.Add(net);
            }
            else
            {
                logger.LogWarning("Invalid known network: {Network}", network);
            }
        }

        logger.LogInformation("Forwarded headers: trusted proxies={Proxies}, " +
            "networks={Networks}, limit={Limit}",
            string.Join(", ", options.KnownProxies),
            string.Join(", ", options.KnownIPNetworks),
            options.ForwardLimit);

        return options;
    }

    /// <summary>
    /// Adds the forwarded headers middleware configured from
    /// <c>ForwardedHeaders</c> (see <see cref="GetForwardedHeadersOptions"/>).
    /// Call this first in the pipeline, so that the client IP address and
    /// scheme are restored before anything else (e.g. the rate limiter,
    /// HTTPS redirection, or the OpenAPI servers URL) uses them.
    /// </summary>
    /// <param name="app">The application builder.</param>
    /// <param name="config">The configuration.</param>
    /// <returns>Application builder.</returns>
    /// <exception cref="ArgumentNullException">app or config</exception>
    public static IApplicationBuilder UseCadmusForwardedHeaders(
        this IApplicationBuilder app, IConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.UseForwardedHeaders(
            GetForwardedHeadersOptions(config, GetLogger(app)));
    }
    #endregion

    #region Pipeline
    /// <summary>
    /// Adds the security headers middleware (see
    /// <see cref="SecurityHeadersMiddleware"/>), configured from the
    /// <c>SecurityHeaders</c> section, unless <c>SecurityHeaders:IsDisabled</c>
    /// is true.
    /// </summary>
    /// <param name="app">The application builder.</param>
    /// <param name="config">The configuration.</param>
    /// <returns>Application builder.</returns>
    /// <exception cref="ArgumentNullException">app or config</exception>
    public static IApplicationBuilder UseSecurityHeaders(
        this IApplicationBuilder app, IConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(app);

        SecurityHeadersOptions options = GetSecurityHeadersOptions(config);
        ILogger logger = GetLogger(app);
        if (options.IsDisabled)
        {
            logger.LogInformation("Security headers: no");
            return app;
        }
        logger.LogInformation("Security headers: yes");
        return app.UseMiddleware<SecurityHeadersMiddleware>(options);
    }

    private static async Task WriteProblemAsync(HttpContext context)
    {
        // do not disclose any detail about the error: it is logged by
        // the exception handler middleware
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/problem+json";

        Dictionary<string, object?> problem = new()
        {
            ["type"] = "https://tools.ietf.org/html/rfc9110#section-15.6.1",
            ["title"] = "An error occurred while processing your request.",
            ["status"] = StatusCodes.Status500InternalServerError,
            ["traceId"] = context.TraceIdentifier
        };
        await JsonSerializer.SerializeAsync(context.Response.Body, problem,
            cancellationToken: context.RequestAborted);
    }

    /// <summary>
    /// Adds the exception handling middleware: in the development environment,
    /// this is the developer exception page; else, unhandled exceptions get
    /// a generic 500 error (as RFC 9457 problem details), without disclosing
    /// any detail about them.
    /// </summary>
    /// <param name="app">The application builder.</param>
    /// <param name="environment">The host environment.</param>
    /// <returns>Application builder.</returns>
    /// <exception cref="ArgumentNullException">app or environment</exception>
    public static IApplicationBuilder UseCadmusExceptionHandler(
        this IApplicationBuilder app, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(environment);

        if (environment.IsDevelopment())
            return app.UseDeveloperExceptionPage();

        return app.UseExceptionHandler(new ExceptionHandlerOptions
        {
            ExceptionHandler = WriteProblemAsync
        });
    }

    /// <summary>
    /// Adds the HTTPS middleware as configured in the <c>Server</c> section:
    /// HSTS when <c>Server:UseHSTS</c> is true (never in the development
    /// environment), and HTTPS redirection when
    /// <c>Server:UseHttpsRedirection</c> is true. Both are disabled by
    /// default, because usually HTTPS is provided by a reverse proxy,
    /// which also redirects HTTP to HTTPS and can add the HSTS header.
    /// The HSTS header is sent only to HTTPS requests: behind a reverse
    /// proxy, this requires the forwarded headers to be configured (see
    /// <see cref="GetForwardedHeadersOptions"/>), so that the API knows
    /// that the original request was HTTPS.
    /// </summary>
    /// <param name="app">The application builder.</param>
    /// <param name="config">The configuration.</param>
    /// <param name="environment">The host environment.</param>
    /// <returns>Application builder.</returns>
    /// <exception cref="ArgumentNullException">app, config, environment
    /// </exception>
    public static IApplicationBuilder UseCadmusHttps(
        this IApplicationBuilder app, IConfiguration config,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(environment);

        ILogger logger = GetLogger(app);

        bool hsts = !environment.IsDevelopment()
            && config.GetValue<bool>("Server:UseHSTS");
        logger.LogInformation("HSTS: {Hsts}", hsts ? "yes" : "no");
        if (hsts) app.UseHsts();

        bool redirect = config.GetValue<bool>("Server:UseHttpsRedirection");
        logger.LogInformation("HTTPS redirection: {Redirect}",
            redirect ? "yes" : "no");
        if (redirect) app.UseHttpsRedirection();

        return app;
    }
    #endregion
}
