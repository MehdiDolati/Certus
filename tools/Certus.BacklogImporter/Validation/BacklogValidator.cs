using Certus.BacklogImporter.Models;

namespace Certus.BacklogImporter.Validation;

public sealed record ValidationResult(bool IsStructuralValid, IReadOnlyList<string> Errors);

public static class BacklogValidator
{
    private static readonly HashSet<string> Priorities = new(StringComparer.Ordinal) { "Urgent", "High", "Medium", "Low" };

    public static ValidationResult ValidateStructural(BacklogDocument document)
    {
        var errors = new List<string>();
        if (document.SchemaVersion != 1)
        {
            errors.Add("schema_version must equal 1.");
        }
        if (!string.Equals(document.Product, "Certus", StringComparison.Ordinal))
        {
            errors.Add("product must equal Certus.");
        }
        if (document.Items.Length == 0)
        {
            errors.Add("items must contain at least one item.");
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in document.Items)
        {
            if (string.IsNullOrWhiteSpace(item.Id) || !seen.Add(item.Id))
            {
                errors.Add($"Item IDs must be non-empty and unique: '{item.Id}'.");
            }
            if (item.GitHub.IssueNumber is <= 0)
            {
                errors.Add($"github.issue_number must be null or positive for '{item.Id}'.");
            }
        }
        return new(errors.Count == 0, errors);
    }

    public static IReadOnlyList<string> ValidateItem(BacklogDocument document, BacklogItem item)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(item.Title))
        {
            errors.Add("title must be non-empty.");
        }
        if (string.IsNullOrWhiteSpace(item.Description))
        {
            errors.Add("description must be non-empty.");
        }
        if (item.Priority is not null && !Priorities.Contains(item.Priority))
        {
            errors.Add("priority must be Urgent, High, Medium, Low, or null.");
        }
        if (item.Parent is not null)
        {
            var parent = document.Items.FirstOrDefault(candidate => candidate.Id == item.Parent);
            if (parent is null)
            {
                errors.Add($"parent '{item.Parent}' does not exist.");
            }
            else if (parent.Type != BacklogItemType.Epic)
            {
                errors.Add("A Feature parent must be an Epic.");
            }
        }
        foreach (var dependency in item.Dependencies)
        {
            if (dependency == item.Id)
            {
                errors.Add("An item cannot depend on itself.");
            }
            else if (document.Items.All(candidate => candidate.Id != dependency))
            {
                errors.Add($"dependency '{dependency}' does not exist.");
            }
        }
        return errors;
    }
}
