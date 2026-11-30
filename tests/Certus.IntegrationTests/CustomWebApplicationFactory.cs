using Certus.Infrastructure.Persistence;
using Certus.Application.Research.DTOs;
using Certus.Application.Research.Ports;
using Certus.Domain.Research.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Certus.IntegrationTests;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly SqliteConnection _connection;
    private readonly bool _ownsConnection;
    private readonly string _researchStorageRoot = Path.Combine(
        Path.GetTempPath(),
        $"certus-integration-research-{Guid.NewGuid():N}");

    public CustomWebApplicationFactory() : this(new SqliteConnection("DataSource=:memory:"), ownsConnection: true)
    {
    }

    internal CustomWebApplicationFactory(SqliteConnection connection) : this(connection, ownsConnection: false)
    {
    }

    private CustomWebApplicationFactory(SqliteConnection connection, bool ownsConnection)
    {
        _connection = connection;
        _ownsConnection = ownsConnection;
    }

    public async Task InitializeAsync()
    {
        if (_connection.State != System.Data.ConnectionState.Open)
            await _connection.OpenAsync();
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ResearchIntake:StorageRoot"] = _researchStorageRoot
            }));

        builder.ConfigureServices(services =>
        {
            // Remove ALL EF Core database-related services
            var toRemove = services.Where(d =>
                d.ServiceType == typeof(DbContextOptions<CertusDbContext>) ||
                d.ServiceType == typeof(CertusDbContext) ||
                d.ImplementationType == typeof(CertusDbContext) ||
                d.ServiceType.FullName?.Contains("EntityFrameworkCore") == true ||
                d.ServiceType.FullName?.Contains("SqlServer") == true).ToList();

            foreach (var descriptor in toRemove)
                services.Remove(descriptor);

            // Add SQLite for testing (EnsureCreated, not migrations)
            services.AddDbContext<CertusDbContext>(options =>
            {
                options.UseSqlite(_connection);
            });

            services.RemoveAll<IQuestionFormulationAgent>();
            services.AddSingleton<IQuestionFormulationAgent, DeterministicQuestionFormulationAgent>();
            services.RemoveAll<IResearchSharedContextProcessor>();
            services.AddSingleton<IResearchSharedContextProcessor, DeterministicSharedContextProcessor>();
        });

        var host = base.CreateHost(builder);

        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CertusDbContext>();
        db.Database.EnsureCreated();

        return host;
    }

    public new async Task DisposeAsync()
    {
        base.Dispose();
        if (_ownsConnection)
            await _connection.DisposeAsync();
        if (Directory.Exists(_researchStorageRoot))
            Directory.Delete(_researchStorageRoot, recursive: true);
    }

    private sealed class DeterministicQuestionFormulationAgent : IQuestionFormulationAgent
    {
        public Task<QuestionFormulationResult> RespondAsync(
            QuestionFormulationRequest request,
            CancellationToken cancellationToken) =>
            Task.FromResult(new QuestionFormulationResult(
                QuestionFormulationResultKind.Clarification,
                "Which observation should be investigated?",
                [],
                null));
    }

    private sealed class DeterministicSharedContextProcessor : IResearchSharedContextProcessor
    {
        public Task<ResearchSharedContextDto> ProcessFileAsync(
            string fileName,
            Stream content,
            CancellationToken cancellationToken) =>
            Task.FromResult(CreateContext(fileName, "text/markdown", null));

        public Task<ResearchSharedContextDto> ProcessUrlAsync(
            Uri url,
            CancellationToken cancellationToken) =>
            Task.FromResult(CreateContext(url.ToString(), "text/plain", url.ToString()));

        public Task<ResearchSharedContextDto> LoadAsync(
            SharedContextReference reference,
            CancellationToken cancellationToken) =>
            Task.FromResult(CreateContext(
                reference.DisplayName,
                reference.MediaType,
                reference.OriginalUrl));

        public Task DeleteAsync(
            ResearchSharedContextDto context,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;

        private static ResearchSharedContextDto CreateContext(
            string displayName,
            string mediaType,
            string? originalUrl) =>
            new(Guid.NewGuid(), displayName, "test-storage-key", mediaType, 0, "test-hash", string.Empty, originalUrl);
    }
}
