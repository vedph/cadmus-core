using Cadmus.Bricks.Api.Services;
using Fusi.Api.Auth.Controllers;
using Fusi.Api.Auth.Models;
using Fusi.Api.Auth.Services;
using Iconclass.Api.Controllers;
using MessagingApi;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Logging;
using Microsoft.IdentityModel.Tokens;
using Mol.Api.Controllers;
using Mufi.Api.Controllers;
using Mufi.Core;
using Mufi.LiteDB;
using Scalar.AspNetCore;
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TaxoStore.Api.Controllers;
using TaxoStore.Api.Controllers.Services;

namespace Cadmus.Bricks.Api;

public class Program
{
    #region CORS
    private static void ConfigureCorsServices(IServiceCollection services,
        ConfigurationManager config)
    {
        string[] origins = ["http://localhost:4200"];

        IConfigurationSection section = config.GetSection("AllowedOrigins");
        if (section.Exists())
        {
            origins = [.. section.AsEnumerable()
                    .Where(p => !string.IsNullOrWhiteSpace(p.Value))
                    .Select(p => p.Value!.Trim())
                    .Distinct()];
        }

        // a "*" origin means any origin: the CORS protocol forbids
        // combining a wildcard origin with credentials, so in this case
        // we allow any origin without credentials
        bool anyOrigin = origins.Contains("*");

        services.AddCors(o => o.AddPolicy("CorsPolicy", builder =>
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
    }
    #endregion

    #region Messaging
    private static void ConfigureMessagingServices(IServiceCollection services,
        ConfigurationManager configuration)
    {
        // configuration sections
        // https://andrewlock.net/adding-validation-to-strongly-typed-configuration-objects-in-asp-net-core/
        services.Configure<MessagingOptions>(configuration.GetSection("Messaging"));
        services.Configure<DotNetMailerOptions>(configuration.GetSection("Mailer"));

        // explicitly register the settings object by delegating to the IOptions object
        services.AddSingleton(resolver =>
            resolver.GetRequiredService<IOptions<MessagingOptions>>().Value);
        services.AddSingleton(resolver =>
            resolver.GetRequiredService<IOptions<DotNetMailerOptions>>().Value);

        // services
        services.AddScoped<IMailerService, DotNetMailerService>();
        services.AddScoped<IMessageBuilderService,
            FileMessageBuilderService>();
    }
    #endregion

    #region Auth
    private static void ConfigureAuthServices(IServiceCollection services,
        ConfigurationManager configuration)
    {
        // user repository service
        services.AddScoped<IUserRepository<NamedUser>,
            UserRepository<NamedUser, IdentityRole>>();

        // identity
        string csTemplate = configuration.GetConnectionString("Auth")!;

        services.AddDbContext<ApplicationDbContext>(options =>
        {
            options.UseNpgsql(string.Format(csTemplate,
                configuration.GetValue<string>("AuthDatabaseName")));
        });

        services.AddIdentity<NamedUser, IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        // JWT authentication from the Jwt section: Jwt:SecureKey (at least
        // 32 chars), Jwt:Issuer, Jwt:Audience, Jwt:ExpirationMinutes
        services.AddJwtBearerAuthentication(configuration);
#if DEBUG
        // use to show more information when troubleshooting JWT issues
        IdentityModelEventSource.ShowPII = true;
#endif
    }
    #endregion

    #region Taxo Store
    private static void ConfigureTaxoStoreServices(IServiceCollection services,
        ConfigurationManager config)
    {
        services.AddTaxoStoreServices(options =>
        {
            // get connection string
            string? connectionString = config.GetConnectionString("TaxoStore");
            if (string.IsNullOrEmpty(connectionString))
            {
                throw new InvalidOperationException(
                    "Connection string 'TaxoStore' not found.");
            }
            options.ConnectionString = connectionString;

            // read auto-initialization flag
            options.EnableAutoInitialization =
                config.GetValue("TaxoStore:EnableAutoInitialization", true);

            // read initialization delay (useful for Docker/PostgreSQL startup)
            options.InitializationDelaySeconds =
                config.GetValue("TaxoStore:InitializationDelaySeconds", 0);
        });
    }
    #endregion

    #region MOL
    private static void ConfigureMol(IServiceCollection services,
        ConfigurationManager configuration)
    {
        services.AddMolServices(options =>
        {
            options.Provider = MolDatabaseProvider.PostgreSQL;
            options.ConnectionString = configuration.GetConnectionString("MolDatabase");
            options.EnableAutoInitialization = configuration.GetSection("Mol")
                .GetValue<bool>("EnableAutoInitialization", true);
            options.InitializationDelaySeconds = configuration.GetSection("Mol")
                .GetValue<int>("InitializationDelaySeconds", 20);
        });
    }
    #endregion

    #region Iconclass
    private static void ConfigureIconclass(IServiceCollection services,
        ConfigurationManager configuration)
    {
        IConfigurationSection section = configuration.GetSection("Iconclass");
        string? cs = configuration.GetConnectionString("Iconclass");

        // Iconclass is an optional service of this API: without a connection
        // string it is not added, so that the other services are unaffected
        if (string.IsNullOrWhiteSpace(cs))
        {
            Console.WriteLine("Iconclass: no connection string, " +
                "Iconclass API not enabled");
            return;
        }

        services.AddIconclassServices(options =>
        {
            options.ConnectionString = cs;
            // a local copy of https://github.com/iconclass/data, used to
            // seed the database when missing; when empty, the database
            // must be already populated (e.g. with the icocl tool)
            options.DataDirectory = section.GetValue<string>("DataDirectory");
            options.Languages = section.GetSection("Languages")
                .Get<string[]>();
            options.IncludeShakespeare = section.GetValue(
                "IncludeShakespeare", true);
            options.EnableAutoInitialization = section.GetValue(
                "EnableAutoInitialization", true);
            options.InitializationDelaySeconds = section.GetValue(
                "InitializationDelaySeconds", 0);
            options.InitializationRetryCount = section.GetValue(
                "InitializationRetryCount", 10);
            // a failure in Iconclass initialization must not stop the
            // whole API: Iconclass endpoints just return 503
            options.StopOnInitializationFailure = section.GetValue(
                "StopOnInitializationFailure", false);
            options.DefaultLanguage = section.GetValue("DefaultLanguage",
                "en")!;
            options.MaxPageSize = section.GetValue("MaxPageSize", 100);
            options.MaxExpandedTerms = section.GetValue("MaxExpandedTerms",
                10);
            options.EnableWikidata = section.GetValue("EnableWikidata", true);
            options.WikidataUserAgent = section.GetValue<string>(
                "WikidataUserAgent");
        });
    }
    #endregion

    #region MUFI
    private static void ConfigureMufi(IServiceCollection services)
    {
        // configure MUFI service
        services.AddSingleton<IMufiRepository>(_ =>
        {
            string path = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            return new LiteDBMufiRepository(
                new MufiRepositoryOptions
                {
                    Source = Path.Combine(path, "mufi.db")
                });
        });

        // configure services
        services.AddControllers()
            .AddApplicationPart(typeof(MolController).Assembly)
            .AddApplicationPart(typeof(MufiController).Assembly)
            .AddControllersAsServices();
    }
    #endregion

    public static async Task Main(string[] args)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

        // get configuration
        IConfiguration config = new ConfigurationService(builder.Environment)
            .Configuration;

        // add controller services and OpenAPI
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(MolController).Assembly)
            .AddApplicationPart(typeof(TaxoTreeController).Assembly)
            .AddControllersAsServices();
        builder.Services.AddOpenApi();

        // configure CORS
        ConfigureCorsServices(builder.Services, builder.Configuration);

        // configure authentication
        ConfigureMessagingServices(builder.Services, builder.Configuration);
        ConfigureAuthServices(builder.Services, builder.Configuration);

        // add response caching
        builder.Services.AddResponseCaching();

        // configure MOL
        ConfigureMol(builder.Services, builder.Configuration);
        // configure MUFI
        ConfigureMufi(builder.Services);
        // configure Iconclass
        ConfigureIconclass(builder.Services, builder.Configuration);
        // controllers are activated as services: register those added by
        // the above modules too (e.g. Iconclass), which were not yet known
        // when AddControllersAsServices was first called
        builder.Services.AddControllers().AddControllersAsServices();
        // configure TaxoStore
        ConfigureTaxoStoreServices(builder.Services, builder.Configuration);

        builder.Services.AddHttpClient();

        // application
        WebApplication app = builder.Build();

        // seed auth database
        await app.SeedAuthAsync();

        // configure the HTTP request pipeline
        app.MapOpenApi();
        app.MapScalarApiReference(options => options.WithTitle("Tree Store Test API"));

        // https://docs.microsoft.com/en-us/aspnet/core/host-and-deploy/linux-nginx?view=aspnetcore-2.2#configure-a-reverse-proxy-server
        app.UseForwardedHeaders(new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor
                | ForwardedHeaders.XForwardedProto
        });

        // CORS
        app.UseCors("CorsPolicy");

        // configure the HTTP request pipeline
        if (app.Environment.IsDevelopment())
        {
            app.UseDeveloperExceptionPage();
        }
        else
        {
            // https://docs.microsoft.com/en-us/aspnet/core/security/enforcing-ssl?view=aspnetcore-5.0&tabs=visual-studio
            app.UseExceptionHandler("/Error");
            if (config.GetValue<bool>("Server:UseHSTS"))
            {
                Console.WriteLine("Using HSTS");
                app.UseHsts();
            }
        }

        app.UseResponseCaching();
        app.UseAuthorization();
        app.MapControllers();
        app.Run();
    }
}