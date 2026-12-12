using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TechWise.Application.Abstractions.Ai;
using TechWise.Application.Abstractions.Audit;
using TechWise.Application.Abstractions.Identity;
using TechWise.Application.Abstractions.Persistence;
using TechWise.Application.Account;
using TechWise.Application.Catalog;
using TechWise.Application.Commerce;
using TechWise.Application.Compatibility;
using TechWise.Application.Decision;
using TechWise.Application.Identity;
using TechWise.Application.Lifecycle;
using TechWise.Application.Marketplace;
using TechWise.Application.Notifications;
using TechWise.Application.Ownership;
using TechWise.Application.Persistence;
using TechWise.Application.ProductTruth;
using TechWise.Application.Search;
using TechWise.Infrastructure.Ai;
using TechWise.Infrastructure.Account;
using TechWise.Infrastructure.Audit;
using TechWise.Infrastructure.Catalog;
using TechWise.Infrastructure.Commerce;
using TechWise.Infrastructure.Compatibility;
using TechWise.Infrastructure.Decision;
using TechWise.Infrastructure.Identity;
using TechWise.Infrastructure.Lifecycle;
using TechWise.Infrastructure.Marketplace;
using TechWise.Infrastructure.Notifications;
using TechWise.Infrastructure.Ownership;
using TechWise.Infrastructure.Persistence;
using TechWise.Infrastructure.ProductTruth;
using TechWise.Infrastructure.Search;

namespace TechWise.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers infrastructure adapters.
    /// <para>
    /// Persistence configuration is validated here: a configured provider with no registered
    /// adapter, or a connection string with no provider, fails startup instead of silently
    /// reporting a database that does not exist. The connection string value is never included in
    /// a validation message.
    /// </para>
    /// </summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        PersistenceOptions persistenceOptions,
        JwtOptions? jwtOptions = null,
        bool enableSensitiveDataLogging = false,
        Microsoft.Extensions.Configuration.IConfiguration? configuration = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(persistenceOptions);

        var errors = persistenceOptions.Validate().ToList();
        var isSqlServer = PersistenceOptions.IsSqlServer(persistenceOptions.Provider);

        if (persistenceOptions.IsProviderSelected && !isSqlServer)
        {
            errors.Add(
                $"Persistence:Provider is '{persistenceOptions.Provider.Trim()}' but no persistence adapter is registered "
                + $"for it (registered adapter: '{PersistenceOptions.SqlServer}').");
        }

        if (errors.Count > 0)
        {
            throw new InvalidOperationException(
                "Invalid persistence configuration:"
                + Environment.NewLine
                + string.Join(Environment.NewLine, errors));
        }

        if (isSqlServer)
        {
            RegisterSqlServer(services, persistenceOptions.ConnectionString!, enableSensitiveDataLogging);
            services.AddSingleton<IPersistenceReadinessProbe, SqlServerPersistenceReadinessProbe>();
            services.AddSingleton<IAuditRecorder, DatabaseAuditRecorder>();
            RegisterBusinessServices(services);
        }
        else
        {
            services.AddSingleton<IPersistenceReadinessProbe, NotConfiguredPersistenceReadinessProbe>();
            services.AddSingleton<IAuditRecorder, LoggingAuditRecorder>();
        }

        services.AddSingleton<IIdentityReadinessProbe, UnconfiguredIdentityReadinessProbe>();

        // AI provider: real implementation when configured, unconfigured fallback otherwise.
        // Configuration comes from environment variables (AI_PROVIDER, AI_API_KEY, AI_MODEL,
        // AI_BASE_URL, AI_API_VERSION, AI_TIMEOUT_SECONDS) or the Ai configuration section.
        services.AddHttpClient("TechWiseAi", client =>
        {
            client.DefaultRequestHeaders.Add("Accept", "application/json");
        });

        services.AddSingleton<IAiInterpretationService>(sp =>
        {
            var options = AiOptionsFactory.FromConfiguration(configuration);

            if (options.IsConfigured)
            {
                return new AiInterpretationService(
                    options,
                    sp.GetRequiredService<IHttpClientFactory>(),
                    sp.GetRequiredService<ILogger<AiInterpretationService>>());
            }

            return new UnconfiguredAiInterpretationService();
        });

        services.AddSingleton<Evidence.LocalEvidenceStorage>();
        services.AddScoped<TechWise.Application.Evidence.IEvidenceStorage, Evidence.DatabaseEvidenceStorage>();
        services.AddSingleton<ICurrentUserAccessor, AnonymousCurrentUserAccessor>();

        // Transactional email is dev/console only in this milestone. The provider name is
        // configuration-driven so a deployment can register a real sender without changing services.
        services.Configure<EmailOptions>(options =>
        {
            configuration?.GetSection(EmailOptions.SectionName).Bind(options);

            if (string.IsNullOrWhiteSpace(options.DevOutboxPath))
            {
                options.DevOutboxPath = Path.Combine(Path.GetTempPath(), "techwise-dev-outbox");
            }
        });

        var emailProvider = configuration?.GetValue("Email:Provider", "console") ?? "console";

        if (string.Equals(emailProvider, "console", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IEmailSender, DevelopmentEmailSender>();
        }
        else
        {
            // No SMTP/SendGrid/SES adapter ships here; fail honest instead of pretending delivery.
            services.AddSingleton<IEmailSender, DisabledEmailSender>();
        }

        // Payment is provider-neutral. The mock adapter is the default; a production adapter can be
        // registered by the host without changing CommerceService or any API contract.
        services.TryAddSingleton<IPaymentProvider, MockPaymentProvider>();

        if (jwtOptions is not null && jwtOptions.HasSigningKey)
        {
            services.Configure<JwtOptions>(options =>
            {
                options.Issuer = jwtOptions.Issuer;
                options.Audience = jwtOptions.Audience;
                options.SigningKey = jwtOptions.SigningKey;
                options.LifetimeMinutes = jwtOptions.LifetimeMinutes;
            });

            services.AddHttpContextAccessor();
            services.TryAddSingleton(TimeProvider.System);
            services.AddSingleton<JwtTokenService>();
            services.AddScoped<IIdentityService, IdentityService>();
            services.AddSingleton<IIdentityReadinessProbe, JwtIdentityReadinessProbe>();
            services.AddScoped<ICurrentUserAccessor, JwtCurrentUserAccessor>();
        }

        return services;
    }

    /// <summary>
    /// Business services are data-backed, so they exist only with a real provider. They are scoped
    /// because each depends on the request-scoped <see cref="TechWiseDbContext"/>.
    /// </summary>
    private static void RegisterBusinessServices(IServiceCollection services)
    {
        services.AddScoped<ICatalogService, CatalogService>();
        services.AddScoped<IOfferService, OfferService>();
        services.AddScoped<TechWise.Application.Search.IAiSearchInterpreter, AiSearchInterpreter>();
        services.AddScoped<Search.AiCatalogueSearchService>();
        services.AddScoped<ISearchService, SearchService>();
        services.AddScoped<ICompatibilityService, CompatibilityService>();
        services.AddScoped<IDecisionService, DecisionService>();
        services.AddScoped<IOwnershipService, OwnershipService>();
        services.AddScoped<IMarketplaceService, MarketplaceService>();
        services.AddScoped<IListingPhotoService, ListingPhotoService>();
        services.AddScoped<ILifecycleAdvisorService, LifecycleAdvisorService>();
        services.AddScoped<ICommerceService, CommerceService>();
        services.AddScoped<TechWise.Application.Comparison.IComparisonService, Comparison.ComparisonService>();
        services.AddScoped<TechWise.Application.Admin.IUserAdministrationService, Admin.UserAdministrationService>();
        services.AddScoped<IAiComparisonAdvisor, AiComparisonAdvisor>();
        services.AddScoped<IDecisionInterviewService, DecisionInterviewService>();
        services.AddScoped<IProductFitService, ProductFitService>();
        services.AddScoped<IProductTruthService, ProductTruthService>();
        services.AddScoped<ISavedComparisonService, SavedComparisonService>();
        services.AddScoped<IUserPreferenceService, UserPreferenceService>();
        services.AddScoped<IDecisionHistoryService, DecisionHistoryService>();
    }

    private static void RegisterSqlServer(IServiceCollection services, string connectionString, bool enableSensitiveDataLogging)
    {
        void Configure(DbContextOptionsBuilder options) =>
            options
                .EnableSensitiveDataLogging(enableSensitiveDataLogging)
                .UseSqlServer(connectionString, sql =>
            {
                sql.MigrationsAssembly(typeof(TechWiseDbContext).Assembly.FullName);
                sql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorNumbersToAdd: null);
                sql.CommandTimeout(30);
            });

        // A pooled factory keeps options in the singleton scope, which lets the readiness probe and
        // the audit recorder create short-lived contexts safely. The model is validated at startup
        // so a mapping error fails fast. Connectivity is deliberately not required at startup.
        services.AddPooledDbContextFactory<TechWiseDbContext>(Configure);
        services.AddScoped(sp => sp.GetRequiredService<IDbContextFactory<TechWiseDbContext>>().CreateDbContext());
    }
}
