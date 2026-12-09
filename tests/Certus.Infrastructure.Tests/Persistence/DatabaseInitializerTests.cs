using System.Diagnostics;
using System.Text.RegularExpressions;
using Certus.Domain.Research.Aggregates;
using Certus.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit.Abstractions;

namespace Certus.Infrastructure.Tests.Persistence;

public class DatabaseInitializerTests(ITestOutputHelper output)
{
    internal const string OptIn = "CERTUS_TEST_SQL_INITIALIZER";
    private const string InitialMigration = "20260714194959_InitialCreate";

    [DisposableSqlServerFact]
    public async Task InitializeAsync_FreshAndLegacyDatabases_Should_ApplyMigrationsAndPreserveExistingRows()
    {
        await using var server = new DisposableSqlServer();
        await server.StartAsync();
        await using var fresh = server.CreateContext("CertusInitializerFresh");
        var expectedMigrations = fresh.Database.GetMigrations().ToArray();
        Assert.Contains(InitialMigration, expectedMigrations);

        await DatabaseInitializer.InitializeAsync(fresh);

        Assert.Equal(expectedMigrations, await fresh.Database.GetAppliedMigrationsAsync());
        var saved = new ResearchQuestion("Will the initializer preserve a saved question?");
        fresh.ResearchQuestions.Add(saved);
        await fresh.SaveChangesAsync();
        fresh.ChangeTracker.Clear();

        await DatabaseInitializer.InitializeAsync(fresh);

        var reloaded = await fresh.ResearchQuestions.AsNoTracking().SingleAsync();
        Assert.Equal(saved.Id, reloaded.Id);
        Assert.Equal(saved.QuestionText, reloaded.QuestionText);
        Assert.Equal(expectedMigrations, await fresh.Database.GetAppliedMigrationsAsync());

        await using var noHistory = server.CreateContext("CertusInitializerNoHistory");
        await noHistory.GetService<IMigrator>().MigrateAsync(InitialMigration);
        await noHistory.Database.ExecuteSqlRawAsync("DROP TABLE [__EFMigrationsHistory]");
        await DatabaseInitializer.InitializeAsync(noHistory);
        Assert.Equal(expectedMigrations, await noHistory.Database.GetAppliedMigrationsAsync());

        await using var emptyHistory = server.CreateContext("CertusInitializerEmptyHistory");
        await emptyHistory.GetService<IMigrator>().MigrateAsync(InitialMigration);
        await emptyHistory.Database.ExecuteSqlRawAsync("DELETE FROM [__EFMigrationsHistory]");
        await DatabaseInitializer.InitializeAsync(emptyHistory);
        Assert.Equal(expectedMigrations, await emptyHistory.Database.GetAppliedMigrationsAsync());

        output.WriteLine("Verified fresh initialization, migration replay with a saved question, and both legacy history states on a disposable SQL Server.");
    }

    private sealed class DisposableSqlServer : IAsyncDisposable
    {
        private const string Image = "mcr.microsoft.com/mssql/server:2022-latest";
        private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(90);
        private readonly string _name = $"certus-e11-initializer-{Guid.NewGuid():N}";
        private readonly string _password = $"LocalInitializer!{Guid.NewGuid():N}";
        private string _port = string.Empty;
        private bool _started;

        public async Task StartAsync()
        {
            var endpoint = await DockerAsync(["context", "inspect", "--format", "{{.Endpoints.docker.Host}}"]);
            var environmentHost = Environment.GetEnvironmentVariable("DOCKER_HOST");
            if (!IsLocalDocker(endpoint) || (!string.IsNullOrEmpty(environmentHost) && !IsLocalDocker(environmentHost)))
                throw new InvalidOperationException("The initializer test requires a local Docker daemon.");

            await DockerAsync(["run", "--detach", "--rm", "--pull", "never", "--name", _name, "--publish", "127.0.0.1::1433",
                "--env", "ACCEPT_EULA=Y", "--env", "MSSQL_PID=Developer", "--env", "MSSQL_SA_PASSWORD", Image], _password);
            _started = true;
            var binding = Regex.Match(await DockerAsync(["port", _name, "1433/tcp"]), @"^127\.0\.0\.1:(\d+)$");
            Assert.True(binding.Success, "The disposable SQL Server must publish only on loopback.");
            _port = binding.Groups[1].Value;

            using var deadline = new CancellationTokenSource(StartupTimeout);
            while (true)
            {
                try
                {
                    await using var connection = new SqlConnection(ConnectionString("master"));
                    await connection.OpenAsync(deadline.Token);
                    return;
                }
                catch (SqlException) when (!deadline.IsCancellationRequested)
                {
                    await Task.Delay(500, deadline.Token);
                }
            }
        }

        public CertusDbContext CreateContext(string database) =>
            new(new DbContextOptionsBuilder<CertusDbContext>().UseSqlServer(ConnectionString(database)).Options);

        public async ValueTask DisposeAsync()
        {
            if (_started)
                await DockerAsync(["stop", "--time", "10", _name]);
        }

        private string ConnectionString(string database) =>
            $"Server=127.0.0.1,{_port};Database={database};User ID=sa;Password={_password};Encrypt=True;TrustServerCertificate=True;Connect Timeout=2;Pooling=False";

        private static bool IsLocalDocker(string endpoint) =>
            endpoint.StartsWith("npipe:////./pipe/", StringComparison.OrdinalIgnoreCase) ||
            endpoint.StartsWith("unix:///", StringComparison.Ordinal);

        private static async Task<string> DockerAsync(string[] arguments, string? password = null)
        {
            var start = new ProcessStartInfo("docker") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            foreach (var argument in arguments)
                start.ArgumentList.Add(argument);
            if (password is not null)
                start.Environment["MSSQL_SA_PASSWORD"] = password;
            using var process = Process.Start(start) ?? throw new InvalidOperationException("Unable to start Docker.");
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            try
            {
                await process.WaitForExitAsync().WaitAsync(StartupTimeout);
            }
            catch (TimeoutException)
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
                throw;
            }
            if (process.ExitCode != 0)
            {
                var error = (await stderr).Trim();
                if (password is not null)
                    error = error.Replace(password, "[redacted]", StringComparison.Ordinal);
                throw new InvalidOperationException($"Docker {arguments[0]} failed: {error}");
            }
            return (await stdout).Trim();
        }
    }
}

internal sealed class DisposableSqlServerFactAttribute : FactAttribute
{
    public DisposableSqlServerFactAttribute()
    {
        if (Environment.GetEnvironmentVariable(DatabaseInitializerTests.OptIn) != "1")
            Skip = "Set CERTUS_TEST_SQL_INITIALIZER=1 to opt in to the disposable SQL Server initializer test.";
    }
}
