using Certus.BacklogImporter.GitHub;
using Certus.BacklogImporter.Parsing;
using Certus.BacklogImporter.Reporting;
using Certus.BacklogImporter.Validation;
using Certus.BacklogImporter.YAML;

namespace Certus.BacklogImporter.Import;

public static class ApplyCommand
{
    public static async Task<int> RunAsync(string[] args)
    {
        var options = CliOptions.Parse(args, "apply");
        if (!options.IsValid)
        {
            Console.Error.WriteLine("Invalid Apply options.");
            return 2;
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

        var preview = await PreviewCommand.RunAsync(args);
        if (preview == 3)
        {
            return 3;
        }
        if (preview != 0)
        {
            return preview;
        }

        var readClientForPreflight = new GitHubReadClient();
        try
        {
            var identityResult = await readClientForPreflight.GetAuthenticatedIdentityAsync();
            var repositoryAccessible = await readClientForPreflight.RepositoryExistsAsync(options.Repository);
            var environmentResult = await readClientForPreflight.DiscoverEnvironmentAsync(options.Repository, options.Project);
            var identity = identityResult.IsFound ? identityResult.Value!.Login : string.Empty;
            var environment = environmentResult.IsFound ? environmentResult.Value : null;
            var preflight = Preflight.Validate(environment, !string.IsNullOrWhiteSpace(identity), repositoryAccessible);
            if (!preflight.Success)
            {
                foreach (var error in preflight.Errors)
                {
                    Console.Error.WriteLine(error);
                }
                Console.WriteLine("Preflight failed. No mutations occurred.");
                return 3;
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Preflight failed: {ex.Message}");
            return 3;
        }

        Console.Write("Apply the complete plan? Type 'yes' to confirm: ");
        var response = Console.In.ReadLine();
        if (!string.Equals(response?.Trim(), "yes", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("Apply rejected. No mutations occurred.");
            return 1;
        }

        var readClient = new GitHubReadClient();
        var mutationClient = new GitHubMutationClient();
        var writer = new BacklogWriter();
        var orchestrator = new ImportOrchestrator(readClient, mutationClient, writer);
        var report = await orchestrator.ApplyAsync(options.Backlog, options.Repository, options.Project, parse.Document);
        Console.WriteLine(report.Render());
        return 0;
    }
}
