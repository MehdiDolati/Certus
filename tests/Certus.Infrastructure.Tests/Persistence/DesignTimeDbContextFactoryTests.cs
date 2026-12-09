using System.Collections;
using System.Text.Json;
using Certus.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Certus.Infrastructure.Tests.Persistence;

[CollectionDefinition("Design-time configuration", DisableParallelization = true)]
public class DesignTimeConfigurationCollection
{
}

[Collection("Design-time configuration")]
public class DesignTimeDbContextFactoryTests
{
    private const string ConnectionVariable = "ConnectionStrings__DefaultConnection";

    [Theory]
    [InlineData(false, false, false, "Certus")]
    [InlineData(true, false, false, "BaseFixture")]
    [InlineData(true, true, false, "DevelopmentFixture")]
    [InlineData(true, true, true, "EnvironmentFixture")]
    public void CreateDbContext_WithDifferentConfigurationSources_Should_SelectExpectedDatabaseWithoutConnecting(
        bool hasBase, bool hasDevelopment, bool hasEnvironment, string expected)
    {
        var root = Path.Combine(Path.GetTempPath(), $"certus-design-time-{Guid.NewGuid():N}");
        var dashboard = Path.Combine(root, "Certus.Dashboard");
        var infrastructure = Path.Combine(root, "Certus.Infrastructure");
        var previousDirectory = Directory.GetCurrentDirectory();
        var previousOverrides = Environment.GetEnvironmentVariables().Cast<DictionaryEntry>()
            .Where(entry => IsDefaultConnectionVariable((string)entry.Key)).ToArray();

        try
        {
            Directory.CreateDirectory(dashboard);
            Directory.CreateDirectory(infrastructure);
            File.WriteAllText(Path.Combine(dashboard, "appsettings.json"), hasBase ? Configuration("BaseFixture") : "{}");
            if (hasDevelopment)
                File.WriteAllText(Path.Combine(dashboard, "appsettings.Development.json"), Configuration("DevelopmentFixture"));
            foreach (var entry in previousOverrides)
                Environment.SetEnvironmentVariable((string)entry.Key, null);
            if (hasEnvironment)
                Environment.SetEnvironmentVariable(ConnectionVariable, ConnectionString("EnvironmentFixture"));
            Directory.SetCurrentDirectory(infrastructure);

            using var db = new DesignTimeDbContextFactory().CreateDbContext([]);

            Assert.True(db.Database.IsSqlServer());
            Assert.Equal(expected, new SqlConnectionStringBuilder(db.Database.GetConnectionString()).InitialCatalog);
            Assert.Equal(System.Data.ConnectionState.Closed, db.Database.GetDbConnection().State);
        }
        finally
        {
            Directory.SetCurrentDirectory(previousDirectory);
            Environment.SetEnvironmentVariable(ConnectionVariable, null);
            foreach (var entry in previousOverrides)
                Environment.SetEnvironmentVariable((string)entry.Key, (string?)entry.Value);
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    private static bool IsDefaultConnectionVariable(string key) =>
        key.Replace("__", ":", StringComparison.Ordinal).Equals("ConnectionStrings:DefaultConnection", StringComparison.OrdinalIgnoreCase) ||
        key.Equals("SQLCONNSTR_DefaultConnection", StringComparison.OrdinalIgnoreCase) ||
        key.Equals("SQLAZURECONNSTR_DefaultConnection", StringComparison.OrdinalIgnoreCase) ||
        key.Equals("MYSQLCONNSTR_DefaultConnection", StringComparison.OrdinalIgnoreCase) ||
        key.Equals("CUSTOMCONNSTR_DefaultConnection", StringComparison.OrdinalIgnoreCase);

    private static string Configuration(string database) =>
        JsonSerializer.Serialize(new { ConnectionStrings = new { DefaultConnection = ConnectionString(database) } });

    private static string ConnectionString(string database) =>
        $"Server=127.0.0.1,1;Database={database};Connect Timeout=1";
}
