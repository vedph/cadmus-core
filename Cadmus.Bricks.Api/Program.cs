using Cadmus.Api.Security;
using Cadmus.Bricks.Api.Services;
using Fusi.Api.Auth.Controllers;
using Fusi.Api.Auth.Models;
using Fusi.Api.Auth.Services;
using Iconclass.Api.Controllers;
using MessagingApi;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Logging;
using Mol.Api.Controllers;
using Mufi.Api.Controllers;
using Scalar.AspNetCore;
using System;
using System.Linq;
using System.Threading.Tasks;
using TaxoStore.Api.Controllers;
using TaxoStore.Api.Controllers.Services;

namespace Cadmus.Bricks.Api;

public class Program
{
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

        // security (Server header, HSTS options, safe proxy) and CORS
        builder.Services.AddCadmusSecurity(builder.Configuration);
        builder.Services.AddCadmusCors(builder.Configuration);

        // configure authentication
        ConfigureMessagingServices(builder.Services, builder.Configuration);
        ConfigureAuthServices(builder.Services, builder.Configuration);

        // add response caching
        builder.Services.AddResponseCaching();

        // MOL (endpoints under api/mol)
        builder.Services.AddMolServices(options =>
        {
            options.Provider = MolDatabaseProvider.PostgreSQL;
            options.ConnectionString = builder.Configuration.GetConnectionString("Mol");
            options.StopOnInitializationFailure = false;
        });

        // MUFI (endpoints under api/mufi)
        builder.Services.AddMufiServices(builder.Configuration);

        // configure Iconclass
        IConfigurationSection section = config.GetSection("Iconclass");
        builder.Services.AddIconclassServices(options =>
        {
            options.ConnectionString = config.GetConnectionString("Iconclass");
            options.DataDirectory = section["DataDirectory"];
            options.Languages = section.GetSection("Languages").Get<string[]>();
            options.InitializationDelaySeconds =
                section.GetValue("InitializationDelaySeconds", 0);
            options.WikidataUserAgent = section["WikidataUserAgent"];
        });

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

        // security pipeline (see Cadmus.Api.Security): forwarded headers
        // (first, so that everything after it sees the client IP and the
        // original scheme), security headers, exception handler, HTTPS
        // (HSTS and redirection when enabled in Server), CORS, authentication
        SecurityConfigurator.UseCadmusForwardedHeaders(app, config);
        SecurityConfigurator.UseSecurityHeaders(app, config);
        SecurityConfigurator.UseCadmusExceptionHandler(app, app.Environment);
        SecurityConfigurator.UseCadmusHttps(app, config, app.Environment);
        app.UseCors(SecurityConfigurator.CorsPolicyName);
        app.UseAuthentication();
        app.UseResponseCaching();
        app.UseAuthorization();

        // endpoints
        app.MapOpenApi();
        app.MapScalarApiReference(options => options.WithTitle("Tree Store Test API"));
        app.MapControllers();
        app.Run();
    }
}