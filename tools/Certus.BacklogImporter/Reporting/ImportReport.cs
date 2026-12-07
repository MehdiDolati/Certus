using Certus.BacklogImporter.Models;

namespace Certus.BacklogImporter.Reporting;

public sealed class ImportReport
{
    public List<ImportPlanItem> Items { get; } = [];
    public string? ConfirmationOutcome { get; set; }
    public string? PreflightOutcome { get; set; }

    public int Count(ImportClassification classification) =>
        Items.Count(item => item.Classification == classification);

    public string Render()
    {
        var lines = new List<string>
        {
            $"CREATE={Count(ImportClassification.CREATE)}",
            $"ALREADY_IMPORTED={Count(ImportClassification.ALREADY_IMPORTED)}",
            $"RESUME={Count(ImportClassification.RESUME)}",
            $"SKIPPED={Count(ImportClassification.SKIPPED)}",
            $"CONFLICT={Count(ImportClassification.CONFLICT)}",
            $"INVALID={Count(ImportClassification.INVALID)}"
        };

        foreach (var item in Items)
        {
            var number = item.ExistingIssue is null ? string.Empty : $" #{item.ExistingIssue.Number}";
            var link = item.IssueUrl is null ? string.Empty : $" ({item.IssueUrl})";
            var cause = string.IsNullOrWhiteSpace(item.FailureCause) ? string.Empty : $" - {item.FailureCause}";
            var sideEffects = new List<string>(2);
            if (item.IssueCreatedThisRun)
            {
                sideEffects.Add("Issue created");
            }
            if (item.YamlMappingPersistedThisRun)
            {
                sideEffects.Add("YAML mapping saved");
            }
            var effects = sideEffects.Count == 0 ? string.Empty : $" [Side effects: {string.Join("; ", sideEffects)}]";
            lines.Add($"{item.Classification} {item.Item.Id}{number}{link}{cause}{effects}");
        }

        if (!string.IsNullOrEmpty(ConfirmationOutcome))
        {
            lines.Add($"Confirmation: {ConfirmationOutcome}");
        }
        if (!string.IsNullOrEmpty(PreflightOutcome))
        {
            lines.Add($"Preflight: {PreflightOutcome}");
        }
        return string.Join(Environment.NewLine, lines);
    }
}
