using System.Text.Json;
using Certus.Infrastructure.Research;
using FluentAssertions;

namespace Certus.Infrastructure.Tests.Research;

public class ResearchIntakeConfigurationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ResearchIntakeConfiguration_MissingOrBlankStorageRoot_Should_FailClearly(string? storageRoot)
    {
        var options = new ResearchIntakeOptions { StorageRoot = storageRoot };

        var act = () => options.ResolveStorageRoot(Path.GetTempPath());

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*ResearchIntake:StorageRoot*");
    }

    [Fact]
    public void ResearchIntakeConfiguration_DefaultRoot_Should_ResolveAgainstDashboardContentRoot()
    {
        var repositoryRoot = FindRepositoryRoot();
        var appSettingsPath = Path.Combine(repositoryRoot, "src", "Certus.Dashboard", "appsettings.json");
        using var appSettings = JsonDocument.Parse(File.ReadAllText(appSettingsPath));
        var storageRoot = appSettings.RootElement
            .GetProperty("ResearchIntake")
            .GetProperty("StorageRoot")
            .GetString();
        var contentRoot = Path.Combine(Path.GetTempPath(), "CertusDashboardContentRoot");
        var options = new ResearchIntakeOptions { StorageRoot = storageRoot };

        var resolvedRoot = options.ResolveStorageRoot(contentRoot);

        resolvedRoot.Should().Be(Path.GetFullPath(Path.Combine(contentRoot, "AppData", "research-intake")));
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Certus.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("Could not locate the Certus repository root.");
    }
}
