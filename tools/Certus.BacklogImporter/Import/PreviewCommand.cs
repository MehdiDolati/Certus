using Certus.BacklogImporter.Discovery;
using Certus.BacklogImporter.GitHub;
using Certus.BacklogImporter.Models;
using Certus.BacklogImporter.Parsing;
using Certus.BacklogImporter.Reporting;
using Certus.BacklogImporter.Validation;

namespace Certus.BacklogImporter.Import;

public static class PreviewCommand
{
    internal static string FormatEnvironmentFailure(
        ReadResult<GitHubEnvironment> result,
        string project)
    {
        var summary = result.Outcome switch
        {
            ReadOutcome.NotFound =>
                $"GitHub Project '{project}' was not found.",
            ReadOutcome.Inaccessible =>
                $"GitHub Project '{project}' is inaccessible or unauthorized.",
            ReadOutcome.Ambiguous =>
                $"GitHub Project '{project}' discovery was ambiguous.",
            ReadOutcome.ApiFailure =>
                $"GitHub Project '{project}' discovery failed.",
            _ =>
                $"GitHub Project '{project}' discovery returned an unexpected result."
        };

        return string.IsNullOrWhiteSpace(result.Message) || result.Message == summary
            ? summary
            : $"{summary} {result.Message}";
    }

    public static Task<int> RunAsync(string[] args) =>
        RunAsync(args, new GitHubReadClient(), Console.Out, Console.Error);

    internal static async Task<int> RunAsync(
        string[] args,
        IGitHubReadClient readClient,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken = default)
    {
        var options = CliOptions.Parse(args, "preview");
        if (!options.IsValid)
        {
            error.WriteLine("Invalid Preview options.");
            return 1;
        }

        var document = LoadValidatedBacklog(options.Backlog, error);
        if (document is null)
        {
            return 2;
        }

        try
        {
            var environmentResult = await readClient.DiscoverEnvironmentAsync(
                options.Repository, options.Project, cancellationToken);
            if (!environmentResult.IsFound)
            {
                error.WriteLine(FormatEnvironmentFailure(environmentResult, options.Project));
                return 3;
            }

            var report = await BuildPlanAsync(document, options.Repository, readClient, cancellationToken);
            output.WriteLine(report.Render());
            return 0;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            error.WriteLine($"GitHub discovery failed: {ex.Message}");
            return 3;
        }
    }

    internal static BacklogDocument? LoadValidatedBacklog(string path, TextWriter error)
    {
        if (!File.Exists(path))
        {
            error.WriteLine($"Backlog file not found: {path}");
            return null;
        }

        var parse = BacklogYamlParser.TryLoadFile(path);
        if (!parse.Success || parse.Document is null)
        {
            foreach (var message in parse.Errors)
            {
                error.WriteLine(message);
            }
            return null;
        }

        var structural = BacklogValidator.ValidateStructural(parse.Document);
        if (!structural.IsStructuralValid)
        {
            foreach (var message in structural.Errors)
            {
                error.WriteLine(message);
            }
            return null;
        }

        return parse.Document;
    }

    internal static async Task<ImportReport> BuildPlanAsync(
        BacklogDocument document,
        string repository,
        IGitHubReadClient readClient,
        CancellationToken cancellationToken)
    {
        var planner = new PreviewPlanner();
        var report = planner.Build(document);
        foreach (var planned in report.Items)
        {
            var exactResult = await BacklogDiscovery.ResolveAsync(
                readClient,
                repository,
                planned.Item,
                cancellationToken);

            if (exactResult.Outcome == ReadOutcome.Ambiguous)
            {
                planned.Classification = ImportClassification.CONFLICT;
                planned.FailureCause = exactResult.Message ?? "Ambiguous exact identity.";
            }
            else if (exactResult.Outcome == ReadOutcome.Inaccessible ||
                     exactResult.Outcome == ReadOutcome.ApiFailure)
            {
                planned.Classification = ImportClassification.CONFLICT;
                planned.FailureCause = exactResult.Message ?? "GitHub Issue discovery failed.";
            }
            else if (exactResult.Outcome == ReadOutcome.Found)
            {
                var exact = exactResult.Value!;
                planned.ExistingIssue = exact;
                var metadataResult = ImporterMetadata.TryParse(exact.Body);
                if (!metadataResult.IsValid)
                {
                    planned.Classification = ImportClassification.CONFLICT;
                    planned.FailureCause = "Importer metadata is missing, malformed, duplicate, or ambiguous.";
                }
                else
                {
                    planned.Operations = metadataResult.Metadata!;
                    planned.Classification = planned.Operations.IssueCreated == OperationState.Completed
                        ? ImportClassification.ALREADY_IMPORTED
                        : ImportClassification.RESUME;
                    planned.FailureCause = ConflictClassifier.DetectExistingDifference(exact, planned.Item);
                }
            }
        }

        return report;
    }
}
