using Certus.BacklogImporter.Discovery;
using Certus.BacklogImporter.GitHub;
using Certus.BacklogImporter.Parsing;
using Certus.BacklogImporter.Reporting;
using Certus.BacklogImporter.Validation;
using Certus.BacklogImporter.Models;

namespace Certus.BacklogImporter.Import;

public static class PreviewCommand
{
    internal static string FormatEnvironmentFailure(
        ReadResult<GitHubEnvironment> result,
        string project)
    {
        var detail = string.IsNullOrWhiteSpace(result.Message)
            ? string.Empty
            : $" {result.Message}";

        return result.Outcome switch
        {
            ReadOutcome.NotFound =>
                $"GitHub Project '{project}' was not found.",
            ReadOutcome.Inaccessible =>
                $"GitHub Project '{project}' is inaccessible or unauthorized.{detail}",
            ReadOutcome.Ambiguous =>
                $"GitHub Project '{project}' discovery was ambiguous.{detail}",
            ReadOutcome.ApiFailure =>
                $"GitHub Project '{project}' discovery failed.{detail}",
            _ =>
                $"GitHub Project '{project}' discovery returned an unexpected result."
        };
    }

    public static async Task<int> RunAsync(string[] args)
    {
        var options = CliOptions.Parse(args, "preview");
        if (!options.IsValid)
        {
            Console.Error.WriteLine("Invalid Preview options.");
            return 1;
        }

        if (!File.Exists(options.Backlog))
        {
            Console.Error.WriteLine($"Backlog file not found: {options.Backlog}");
            return 2;
        }

        var parse = BacklogYamlParser.TryLoadFile(options.Backlog);
        if (!parse.Success || parse.Document is null)
        {
            foreach (var error in parse.Errors)
            {
                Console.Error.WriteLine(error);
            }
            return 2;
        }

        var structural = BacklogValidator.ValidateStructural(parse.Document);
        if (!structural.IsStructuralValid)
        {
            foreach (var error in structural.Errors)
            {
                Console.Error.WriteLine(error);
            }
            return 2;
        }

        var readClient = new GitHubReadClient();
        ReadResult<GitHubEnvironment> environmentResult;
        try
        {
            environmentResult = await readClient.DiscoverEnvironmentAsync(options.Repository, options.Project);
            if (!environmentResult.IsFound)
            {
                Console.Error.WriteLine(FormatEnvironmentFailure(environmentResult, options.Project));
                return 3;
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"GitHub discovery failed: {ex.Message}");
            return 3;
        }

        var planner = new PreviewPlanner();
        var report = planner.Build(parse.Document);
        foreach (var planned in report.Items)
        {
            var exactResult = await BacklogDiscovery.ResolveAsync(
                readClient,
                options.Repository,
                planned.Item);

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
                    planned.Classification = planned.Operations.IssueCreated == Models.OperationState.Completed
                        ? ImportClassification.ALREADY_IMPORTED
                        : ImportClassification.RESUME;
                    planned.FailureCause = ConflictClassifier.DetectExistingDifference(exact, planned.Item);
                }
            }
        }

        Console.WriteLine(report.Render());
        return 0;
    }
}
