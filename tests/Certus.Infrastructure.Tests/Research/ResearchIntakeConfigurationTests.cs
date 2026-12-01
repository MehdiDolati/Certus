using System.Text.Json;
using Certus.Infrastructure;
using Certus.Infrastructure.Research;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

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

    [Fact]
    public void ResearchIntakeConfiguration_AbsoluteStorageRoot_Should_NotBeCombinedWithContentRoot()
    {
        var storageRoot = Path.Combine(Path.GetTempPath(), "CertusResearchIntakeAbsolute");
        var options = new ResearchIntakeOptions { StorageRoot = storageRoot };

        options.ResolveStorageRoot("relative-content-root").Should().Be(Path.GetFullPath(storageRoot));
    }

    [Fact]
    public void ResearchIntakeConfiguration_InvalidPath_Should_FailWithConfigurationContext()
    {
        var options = new ResearchIntakeOptions { StorageRoot = "\0" };

        var act = () => options.ResolveStorageRoot(Path.GetTempPath());

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*valid local directory path*");
    }

    [Fact]
    public void ResearchIntakeConfiguration_BlankContentRoot_Should_Reject()
    {
        var options = new ResearchIntakeOptions { StorageRoot = "research-data" };

        var act = () => options.ResolveStorageRoot(" ");

        act.Should().Throw<ArgumentException>()
            .WithParameterName("contentRootPath");
    }

    [Fact]
    public void ResearchIntakeConfiguration_RegisteredValidator_Should_ReturnSuccessOrConfigurationFailure()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ResearchIntake:StorageRoot"] = "research-data"
            })
            .Build();
        var environment = new TestHostEnvironment(Path.GetTempPath());
        var services = new ServiceCollection();
        services.AddInfrastructure(configuration, environment);
        using var provider = services.BuildServiceProvider();
        var validator = provider.GetRequiredService<IValidateOptions<ResearchIntakeOptions>>();

        var valid = validator.Validate(
            Options.DefaultName,
            new ResearchIntakeOptions { StorageRoot = "research-data" });
        var invalid = validator.Validate(
            Options.DefaultName,
            new ResearchIntakeOptions { StorageRoot = " " });

        valid.Succeeded.Should().BeTrue();
        invalid.Succeeded.Should().BeFalse();
        invalid.FailureMessage.Should().Contain("ResearchIntake:StorageRoot");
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

    private sealed class TestHostEnvironment(string contentRootPath) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Certus.Infrastructure.Tests";
        public string ContentRootPath { get; set; } = contentRootPath;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
