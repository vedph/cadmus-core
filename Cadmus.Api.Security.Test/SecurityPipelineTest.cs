using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Primitives;
using System;
using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;
using Xunit;

namespace Cadmus.Api.Security.Test;

/// <summary>
/// Tests for the security pipeline, run on a test server with the same
/// middleware order used by Cadmus APIs.
/// </summary>
public sealed class SecurityPipelineTest
{
    private static async Task<WebApplication> CreateAppAsync(
        Dictionary<string, string?>? settings = null,
        string environment = "Production")
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseTestServer();
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(settings ?? []);

        IConfiguration config = builder.Configuration;
        builder.Services.AddCadmusSecurity(config);
        builder.Services.AddCadmusCors(config);

        WebApplication app = builder.Build();
        app.UseCadmusForwardedHeaders(config);
        app.UseSecurityHeaders(config);
        app.UseCadmusExceptionHandler(app.Environment);
        app.UseCadmusHttps(config, app.Environment);
        app.UseCors(SecurityConfigurator.CorsPolicyName);

        app.MapGet("/api/data", () => Results.Json(new { a = 1 }));
        app.MapGet("/api/cached", (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "public,max-age=60";
            return Results.Json(new { a = 1 });
        });
        app.MapGet("/api/fail", object () =>
            throw new InvalidOperationException("secret internal detail"));
        app.MapGet("/scalar", () => Results.Content("<html></html>",
            "text/html"));
        app.MapGet("/api/scheme", (HttpContext context) =>
            Results.Text(context.Request.Scheme + " " +
                context.Connection.RemoteIpAddress));

        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private static Task<HttpContext> SendAsync(WebApplication app,
        string path, Action<HttpContext>? configure = null)
    {
        return app.GetTestServer().SendAsync(context =>
        {
            context.Request.Method = "GET";
            context.Request.Path = path;
            context.Request.Host = new HostString("api.example.org");
            context.Connection.RemoteIpAddress = IPAddress.Parse("8.8.8.8");
            configure?.Invoke(context);
        }, TestContext.Current.CancellationToken);
    }

    private static string? Header(HttpContext context, string name) =>
        context.Response.Headers.TryGetValue(name, out StringValues v)
            ? v.ToString() : null;

    [Fact]
    public async Task Data_HasSecurityHeaders()
    {
        await using WebApplication app = await CreateAppAsync();

        HttpContext context = await SendAsync(app, "/api/data");

        Assert.Equal(200, context.Response.StatusCode);
        Assert.Equal("nosniff", Header(context, "X-Content-Type-Options"));
        Assert.Equal("DENY", Header(context, "X-Frame-Options"));
        Assert.Equal(SecurityHeadersOptions.DefaultContentSecurityPolicy,
            Header(context, "Content-Security-Policy"));
        Assert.Contains("frame-ancestors 'none'",
            Header(context, "Content-Security-Policy"));
        Assert.Equal("no-referrer", Header(context, "Referrer-Policy"));
        Assert.Equal(SecurityHeadersOptions.DefaultPermissionsPolicy,
            Header(context, "Permissions-Policy"));
        Assert.Equal("none",
            Header(context, "X-Permitted-Cross-Domain-Policies"));
        Assert.Equal("same-origin",
            Header(context, "Cross-Origin-Opener-Policy"));
        Assert.Equal("no-store", Header(context, "Cache-Control"));
        // HSTS is disabled by default
        Assert.Null(Header(context, "Strict-Transport-Security"));
    }

    [Fact]
    public async Task EndpointCacheControl_Preserved()
    {
        await using WebApplication app = await CreateAppAsync();

        HttpContext context = await SendAsync(app, "/api/cached");

        Assert.Equal("public,max-age=60", Header(context, "Cache-Control"));
    }

    [Fact]
    public async Task Docs_HaveDocsPolicy()
    {
        await using WebApplication app = await CreateAppAsync();

        HttpContext context = await SendAsync(app, "/scalar");

        Assert.Equal(SecurityHeadersOptions.DefaultDocsContentSecurityPolicy,
            Header(context, "Content-Security-Policy"));
    }

    [Fact]
    public async Task Disabled_NoSecurityHeaders()
    {
        await using WebApplication app = await CreateAppAsync(new()
        {
            ["SecurityHeaders:IsDisabled"] = "true"
        });

        HttpContext context = await SendAsync(app, "/api/data");

        Assert.Null(Header(context, "X-Frame-Options"));
        Assert.Null(Header(context, "Content-Security-Policy"));
    }

    [Fact]
    public async Task HeaderOverriddenOrOmitted()
    {
        await using WebApplication app = await CreateAppAsync(new()
        {
            ["SecurityHeaders:FrameOptions"] = "SAMEORIGIN",
            ["SecurityHeaders:CacheControl"] = ""
        });

        HttpContext context = await SendAsync(app, "/api/data");

        Assert.Equal("SAMEORIGIN", Header(context, "X-Frame-Options"));
        Assert.Null(Header(context, "Cache-Control"));
    }

    [Fact]
    public async Task Exception_GenericProblemWithHeaders()
    {
        await using WebApplication app = await CreateAppAsync();

        HttpContext context = await SendAsync(app, "/api/fail");

        Assert.Equal(500, context.Response.StatusCode);
        Assert.Equal("application/problem+json",
            context.Response.ContentType);
        string body = await new System.IO.StreamReader(
            context.Response.Body).ReadToEndAsync(
            TestContext.Current.CancellationToken);
        Assert.DoesNotContain("secret internal detail", body);
        Assert.Contains("\"status\":500", body);
        Assert.Equal("nosniff", Header(context, "X-Content-Type-Options"));
    }

    [Fact]
    public async Task TrustedProxy_SchemeAndClientRestored_HstsSent()
    {
        await using WebApplication app = await CreateAppAsync(new()
        {
            ["Server:UseHSTS"] = "true"
        });

        // the proxy (in a Docker network, trusted by default) forwards an
        // HTTPS request from a public client
        HttpContext context = await SendAsync(app, "/api/scheme", c =>
        {
            c.Connection.RemoteIpAddress = IPAddress.Parse("172.30.0.2");
            c.Request.Headers["X-Forwarded-Proto"] = "https";
            c.Request.Headers["X-Forwarded-For"] = "93.184.216.34";
        });

        string body = await new System.IO.StreamReader(
            context.Response.Body).ReadToEndAsync(
            TestContext.Current.CancellationToken);
        Assert.Equal("https 93.184.216.34", body);
        Assert.Equal("max-age=31536000",
            Header(context, "Strict-Transport-Security"));
    }

    [Fact]
    public async Task UntrustedSender_ForwardedHeadersIgnored()
    {
        await using WebApplication app = await CreateAppAsync(new()
        {
            ["Server:UseHSTS"] = "true"
        });

        HttpContext context = await SendAsync(app, "/api/scheme", c =>
        {
            c.Request.Headers["X-Forwarded-Proto"] = "https";
            c.Request.Headers["X-Forwarded-For"] = "1.2.3.4";
        });

        string body = await new System.IO.StreamReader(
            context.Response.Body).ReadToEndAsync(
            TestContext.Current.CancellationToken);
        Assert.Equal("http 8.8.8.8", body);
        Assert.Null(Header(context, "Strict-Transport-Security"));
    }

    [Fact]
    public async Task ExplicitKnownProxies_OnlyThoseTrusted()
    {
        await using WebApplication app = await CreateAppAsync(new()
        {
            ["ForwardedHeaders:KnownProxies:0"] = "172.30.0.5"
        });

        HttpContext context = await SendAsync(app, "/api/scheme", c =>
        {
            c.Connection.RemoteIpAddress = IPAddress.Parse("172.30.0.2");
            c.Request.Headers["X-Forwarded-For"] = "1.2.3.4";
        });

        string body = await new System.IO.StreamReader(
            context.Response.Body).ReadToEndAsync(
            TestContext.Current.CancellationToken);
        Assert.Equal("http 172.30.0.2", body);
    }

    [Fact]
    public async Task Hsts_Configurable()
    {
        await using WebApplication app = await CreateAppAsync(new()
        {
            ["Server:UseHSTS"] = "true",
            ["Server:HstsMaxAgeDays"] = "730",
            ["Server:HstsIncludeSubDomains"] = "true"
        });

        HttpContext context = await SendAsync(app, "/api/data", c =>
            c.Request.Scheme = "https");

        Assert.Equal("max-age=63072000; includeSubDomains",
            Header(context, "Strict-Transport-Security"));
    }

    [Fact]
    public async Task Hsts_NotInDevelopment()
    {
        await using WebApplication app = await CreateAppAsync(new()
        {
            ["Server:UseHSTS"] = "true"
        }, "Development");

        HttpContext context = await SendAsync(app, "/api/data", c =>
            c.Request.Scheme = "https");

        Assert.Null(Header(context, "Strict-Transport-Security"));
    }

    [Fact]
    public async Task HttpsRedirection_Redirects()
    {
        await using WebApplication app = await CreateAppAsync(new()
        {
            ["Server:UseHttpsRedirection"] = "true",
            ["Server:HttpsPort"] = "443"
        });

        HttpContext context = await SendAsync(app, "/api/data");

        Assert.Equal(307, context.Response.StatusCode);
        Assert.Equal("https://api.example.org/api/data",
            Header(context, "Location"));
    }

    [Fact]
    public async Task Cors_OriginWithTrailingSlashMatched()
    {
        await using WebApplication app = await CreateAppAsync(new()
        {
            ["AllowedOrigins:0"] = "https://app.example.org/"
        });

        HttpContext context = await SendAsync(app, "/api/data", c =>
            c.Request.Headers.Origin = "https://app.example.org");

        Assert.Equal("https://app.example.org",
            Header(context, "Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Cors_OtherOriginRejected()
    {
        await using WebApplication app = await CreateAppAsync(new()
        {
            ["AllowedOrigins:0"] = "https://app.example.org"
        });

        HttpContext context = await SendAsync(app, "/api/data", c =>
            c.Request.Headers.Origin = "https://evil.org");

        Assert.Null(Header(context, "Access-Control-Allow-Origin"));
    }
}
