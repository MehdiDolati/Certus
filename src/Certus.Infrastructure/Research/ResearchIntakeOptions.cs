using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Certus.Infrastructure.Research;

public sealed class ResearchIntakeOptions
{
    public const string SectionName = "ResearchIntake";

    public string? StorageRoot { get; set; }

    public string ResolveStorageRoot(string contentRootPath)
    {
        if (string.IsNullOrWhiteSpace(StorageRoot))
        {
            throw new InvalidOperationException(
                "Configuration value 'ResearchIntake:StorageRoot' must be set to a non-blank path.");
        }

        if (string.IsNullOrWhiteSpace(contentRootPath))
        {
            throw new ArgumentException("The Dashboard content root must be set.", nameof(contentRootPath));
        }

        try
        {
            var path = Path.IsPathRooted(StorageRoot)
                ? StorageRoot
                : Path.Combine(contentRootPath, StorageRoot);

            return Path.GetFullPath(path);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new InvalidOperationException(
                "Configuration value 'ResearchIntake:StorageRoot' must be a valid local directory path.",
                exception);
        }
    }
}

internal sealed class ResearchIntakeOptionsValidator(IHostEnvironment environment)
    : IValidateOptions<ResearchIntakeOptions>
{
    public ValidateOptionsResult Validate(string? name, ResearchIntakeOptions options)
    {
        try
        {
            options.ResolveStorageRoot(environment.ContentRootPath);
            return ValidateOptionsResult.Success;
        }
        catch (InvalidOperationException exception)
        {
            return ValidateOptionsResult.Fail(exception.Message);
        }
    }
}
