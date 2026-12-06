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
            var cause = string.IsNullOrWhiteSpace(item.FailureCause) ? string.Empty : $" - {item.FailureCause}";
            lines.Add($"{item.Classification} {item.Item.Id}{number}{cause}");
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
