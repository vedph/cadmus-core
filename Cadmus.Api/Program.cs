using Cadmus.Api.Services;
using Cadmus.Api.Services.Seeding;
using Cadmus.Core;
using Microsoft.EntityFrameworkCore;
using Serilog;
using System.Diagnostics;
using Cadmus.Core.Config;
using Cadmus.Seed;
using Serilog.Events;
using Scalar.AspNetCore;
using Cadmus.Api.Controllers;
using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Configuration;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Cadmus.Api.Config.Services;
using Cadmus.Api.Config;
using TaxoStore.Api.Controllers;
using TaxoStore.Api.Controllers.Services;

namespace Cadmus.Api
{
    /// <summary>
    /// Program.
    /// </summary>
    public static class Program
    {
        // startup log file name, Serilog is configured later via appsettings.json
        private const string STARTUP_LOG_NAME = "startup.log";

        #region Taxo Store
        private static void ConfigureTaxoStoreServices(IServiceCollection services,
            IConfiguration config)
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

        private static void ConfigureAppServices(IServiceCollection services,
            IConfiguration config)
        {
            // Cadmus repository
            string dataCS = string.Format(
                config.GetConnectionString("Default")!,
                config.GetValue<string>("DatabaseNames:Data"));
            services.AddSingleton<IRepositoryProvider>(
                _ => new AppRepositoryProvider { ConnectionString = dataCS });

            // part seeder factory provider
            services.AddSingleton<IPartSeederFactoryProvider,
                AppPartSeederFactoryProvider>();

            // item browser factory provider
            services.AddSingleton<IItemBrowserFactoryProvider>(_ =>
                new StandardItemBrowserFactoryProvider(
                    config.GetConnectionString("Default")!));

            // metadata builder factory provider
            services.AddSingleton<IItemMetadataBuilderFactoryProvider>(_ =>
                new StandardItemMetadataBuilderFactoryProvider(
                    config.GetConnectionString("Default")!));

            // index and graph
            ServiceConfigurator.ConfigureIndexServices(services, config);
            ServiceConfigurator.ConfigureGraphServices(services, config);

            // taxostore
            ConfigureTaxoStoreServices(services, config);

            // previewer
            services.AddSingleton(p => ServiceConfigurator.GetPreviewer(p, config));

            // walker demo graph repository, only for demo in this app
            services.AddSingleton((_) =>
            {
                return new WalkerDemoGraphRepository(config);
            });
        }

        /// <summary>
        /// Entry point.
        /// </summary>
        /// <param name="args">The arguments.</param>
        public static async Task<int> Main(string[] args)
        {
            // early startup logging to ensure we catch any exceptions
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Debug()
                .MinimumLevel.Override("Microsoft", LogEventLevel.Information)
                .Enrich.FromLogContext()
                .WriteTo.Console()
#if DEBUG
                .WriteTo.File(STARTUP_LOG_NAME, rollingInterval: RollingInterval.Day)
#endif
                .CreateLogger();

            try
            {
                Log.Information("Starting Cadmus API host");

                WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
                ServiceConfigurator.ConfigureLogger(builder);

                IConfiguration config = new ConfigurationService(builder.Environment)
                    .Configuration;

                ServiceConfigurator.ConfigureServices(builder.Services, config,
                    builder.Environment);
                ConfigureAppServices(builder.Services, config);

                builder.Services.AddOpenApi();

                // controllers from Cadmus.Api.Controllers
                builder.Services.AddControllers()
                    .AddApplicationPart(typeof(ItemController).Assembly)
                    // taxostore
                    .AddApplicationPart(typeof(TaxoTreeController).Assembly)
                    .AddControllersAsServices();

                WebApplication app = builder.Build();
                ServiceConfigurator.DumpEnvironmentVars();

                // security pipeline (see ServiceConfigurator.UseSecurityPipeline in
                // Cadmus.Api.Config): forwarded headers, security headers, exception
                // handler, HTTPS (HSTS and redirection), CORS, authentication, rate
                // limiter, authorization. It is configured via the ForwardedHeaders,
                // SecurityHeaders, Server, AllowedOrigins and RateLimit settings: see
                // the Cadmus deployment documentation.
                ServiceConfigurator.UseSecurityPipeline(app, config);
                // proxy
                app.UseResponseCaching();

                // create/seed the databases before serving any request:
                // auth (via HostAuthSeedExtensions), then index, graph and
                // data (via HostSeedExtensions). TaxoStore is initialized
                // by its own hosted service when the host starts.
                await app.SeedAuthAsync();
                await app.SeedAsync();

                // map controllers and Scalar API
                app.MapControllers();
                app.MapOpenApi();
                app.MapScalarApiReference(options =>
                {
                    options.WithTitle("Cadmus API")
                           .AddPreferredSecuritySchemes("Bearer");
                });

                Log.Information("Running API");
                await app.RunAsync();

                return 0;
            }
            catch (Exception ex)
            {
                Log.Fatal(ex, "Cadmus API host terminated unexpectedly");
                Debug.WriteLine(ex.ToString());
                Console.WriteLine(ex.ToString());
                return 1;
            }
            finally
            {
                await Log.CloseAndFlushAsync();
            }
        }
    }
}
