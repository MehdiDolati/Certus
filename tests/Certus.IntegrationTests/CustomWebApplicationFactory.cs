using Certus.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Certus.IntegrationTests;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly SqliteConnection _connection;
    private readonly bool _ownsConnection;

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
    }
}
