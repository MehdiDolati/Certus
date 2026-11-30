using Certus.Domain.RiskAndPortfolio.Repositories;
using Certus.Domain.Strategy.Repositories;
using Certus.Domain.Execution.Repositories;
using Certus.Domain.Market.Repositories;
using Certus.Domain.Evaluation.Repositories;
using Certus.Domain.Coordination.Repositories;
using Certus.Domain.Platform.Repositories;
using Certus.Domain.Platform.Interfaces;
using Certus.Domain.Research.Repositories;
using Certus.Application.Research.Ports;
using Certus.Domain.SharedKernel;
using Certus.Infrastructure;
using Certus.Infrastructure.Persistence;
using Certus.Infrastructure.Persistence.Repositories;
using Certus.Infrastructure.Persistence.Repositories.RiskAndPortfolio;
using Certus.Infrastructure.Persistence.Repositories.Strategy;
using Certus.Infrastructure.Persistence.Repositories.Execution;
using Certus.Infrastructure.Persistence.Repositories.Market;
using Certus.Infrastructure.Persistence.Repositories.Evaluation;
using Certus.Infrastructure.Persistence.Repositories.Coordination;
using Certus.Infrastructure.Persistence.Repositories.Platform;
using Certus.Infrastructure.Persistence.Repositories.Research;
using Certus.Infrastructure.Platform;
using Certus.Infrastructure.Platform.Plugins.MetaTrader4;
using Certus.Infrastructure.Research;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Certus.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? "Server=localhost;Database=Certus;Trusted_Connection=True;TrustServerCertificate=True";

        services.AddDbContext<CertusDbContext>(options =>
            options.UseSqlServer(connectionString));
        services.AddSingleton<IValidateOptions<ResearchIntakeOptions>>(
            new ResearchIntakeOptionsValidator(environment));
        services.AddOptions<ResearchIntakeOptions>()
            .Configure(options =>
                options.StorageRoot = configuration[$"{ResearchIntakeOptions.SectionName}:StorageRoot"])
            .ValidateOnStart();
        services.AddSingleton(sp => new LocalResearchContentStore(
            sp.GetRequiredService<IOptions<ResearchIntakeOptions>>()
                .Value.ResolveStorageRoot(environment.ContentRootPath)));
        services.AddSingleton<IResearchAddressResolver, DnsResearchAddressResolver>();
        services.AddSingleton<IResearchUrlTransport, ResearchUrlTransport>();
        services.AddScoped<ResearchUrlFetcher>();
        services.AddScoped<ResearchSharedContextProcessor>();
        services.AddScoped<IResearchSharedContextProcessor>(sp =>
            sp.GetRequiredService<ResearchSharedContextProcessor>());
        services.TryAddScoped<IQuestionFormulationAgent, UnavailableQuestionFormulationAgent>();

        // Shared
        services.AddScoped<IDomainEventDispatcher, InMemoryDomainEventDispatcher>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        // RiskAndPortfolio
        services.AddScoped<IPortfolioRepository, PortfolioRepository>();
        services.AddScoped<IRiskRepository, RiskRepository>();

        // Strategy
        services.AddScoped<IStrategyDefinitionRepository, StrategyDefinitionRepository>();
        services.AddScoped<IBacktestRepository, BacktestRepository>();

        // Execution
        services.AddScoped<ITradeRepository, TradeRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IExecutionLogRepository, ExecutionLogRepository>();

        // Market
        services.AddScoped<IMarketDataRepository, MarketDataRepository>();
        services.AddScoped<ISignalRepository, SignalRepository>();

        // Evaluation
        services.AddScoped<IPerformanceReportRepository, PerformanceReportRepository>();
        services.AddScoped<IPerformanceSnapshotRepository, PerformanceSnapshotRepository>();
        services.AddScoped<IStrategyEvaluationRepository, StrategyEvaluationRepository>();

        // Coordination
        services.AddScoped<IAgentTaskRepository, AgentTaskRepository>();
        services.AddScoped<ISystemHealthRepository, SystemHealthRepository>();

        // Platform
        services.AddScoped<IPlatformConnectionRepository, PlatformConnectionRepository>();
        services.AddScoped<IPlatformDataRepository, PlatformDataRepository>();
        services.AddScoped<IImportedTradeRepository, ImportedTradeRepository>();
        services.AddScoped<IPortfolioDeploymentRepository, PortfolioDeploymentRepository>();
        services.AddScoped<IStrategyMappingRepository, StrategyMappingRepository>();
        services.AddScoped<IResearchQuestionRepository, ResearchQuestionRepository>();
        services.AddScoped<IResearchConversationRepository, ResearchConversationRepository>();
        services.AddScoped<IQuestionObservationArtifactRepository, QuestionObservationArtifactRepository>();
        services.AddSingleton<IFileImportService, FileImportService>();
        services.AddSingleton<IConnectionStatusStore, InMemoryConnectionStatusStore>();
        services.AddSingleton<PluginLoader>();
        services.AddSingleton<IPlatformPluginLoader>(sp => sp.GetRequiredService<PluginLoader>());
        services.AddSingleton<IPlatformPlugin, Mt4Plugin>();
        services.AddHostedService<ConnectionWatcherService>();

        return services;
    }
}
