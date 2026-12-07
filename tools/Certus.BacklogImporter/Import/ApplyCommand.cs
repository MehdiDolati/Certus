using Certus.BacklogImporter.GitHub;
using Certus.BacklogImporter.Models;
using Certus.BacklogImporter.Parsing;
using Certus.BacklogImporter.Reporting;
using Certus.BacklogImporter.YAML;

namespace Certus.BacklogImporter.Import;

public static class ApplyCommand
{
    internal static bool IsAffirmativeResponse(string? response) =>
        string.Equals(response?.Trim(), "yes", StringComparison.OrdinalIgnoreCase);

    public static Task<int> RunAsync(string[] args)
    {
        var readClient = new GitHubReadClient();
        return RunAsync(
            args,
            readClient,
            Console.Out,
            Console.Error,
            static () => Console.IsInputRedirected ? null : Console.In.ReadLine(),
            (backlogPath, repository, environment, document, cancellationToken) =>
            {
                var orchestrator = new ImportOrchestrator(readClient, new GitHubMutationClient(), new BacklogWriter());
                return orchestrator.ApplyAsync(backlogPath, repository, environment, document, cancellationToken);
            });
    }

    internal static async Task<int> RunAsync(
        string[] args,
        IGitHubReadClient readClient,
        TextWriter output,
        TextWriter error,
        Func<string?> readConfirmation,
        Func<string, string, GitHubEnvironment, BacklogDocument, CancellationToken, Task<ImportReport>> applyConfirmed,
        CancellationToken cancellationToken = default)
    {
        var options = CliOptions.Parse(args, "apply");
        if (!options.IsValid)
        {
            error.WriteLine("Invalid Apply options.");
            return 2;
        }
        var document = PreviewCommand.LoadValidatedBacklog(options.Backlog, error);
        if (document is null)
        {
            return 2;
        }

        GitHubEnvironment environment;
        try
        {
            var environmentResult = await readClient.DiscoverEnvironmentAsync(
                options.Repository, options.Project, cancellationToken);
            if (!environmentResult.IsFound)
            {
                return FailPreflight(output, error, [PreviewCommand.FormatEnvironmentFailure(environmentResult, options.Project)]);
            }
            environment = environmentResult.Value!;

            var capabilitiesResult = await readClient.DiscoverReadCapabilitiesAsync(
                options.Repository, environment, cancellationToken);
            if (!capabilitiesResult.IsFound)
            {
                return FailPreflight(output, error,
                    [$"GitHub preflight capability discovery failed ({capabilitiesResult.Outcome}): {capabilitiesResult.Message}"]);
            }

            // Capability discovery requires successful authenticated identity and repository reads.
            var preflight = Preflight.Validate(environment, authenticated: true, repositoryAccessible: true, capabilitiesResult.Value!);
            if (!preflight.Success)
            {
                return FailPreflight(output, error, preflight.Errors);
            }

            var plan = await PreviewCommand.BuildPlanAsync(document, options.Repository, readClient, cancellationToken);
            output.WriteLine(plan.Render());
            foreach (var warning in preflight.UnverifiedPermissions)
            {
                output.WriteLine($"Preflight: {warning}");
            }
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            return FailPreflight(output, error, [$"Preflight failed: {ex.Message}"]);
        }

        cancellationToken.ThrowIfCancellationRequested();
        output.Write("Apply the complete plan? Type 'yes' to confirm: ");
        if (!IsAffirmativeResponse(readConfirmation()))
        {
            output.WriteLine("Apply rejected. No mutations occurred.");
            return 1;
        }

        try
        {
            var report = await applyConfirmed(options.Backlog, options.Repository, environment, document, cancellationToken);
            output.WriteLine(report.Render());
            return 0;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            error.WriteLine($"GitHub Apply infrastructure failure: {ex.Message}");
            return 4;
        }
    }

    private static int FailPreflight(TextWriter output, TextWriter error, IReadOnlyList<string> messages)
    {
        foreach (var message in messages)
        {
            error.WriteLine(message);
        }
        output.WriteLine("Preflight failed. No mutations occurred.");
        return 3;
    }
}
