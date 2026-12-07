using Certus.BacklogImporter.Models;

namespace Certus.BacklogImporter.Validation;

public sealed record ValidationResult(bool IsStructuralValid, IReadOnlyList<string> Errors);

public static class BacklogValidator
{
    private static readonly HashSet<string> Priorities = new(StringComparer.Ordinal) { "Urgent", "High", "Medium", "Low" };
    private static readonly HashSet<string> Scopes = new(StringComparer.Ordinal)
    {
        "mandatory-release-1",
        "high-priority-non-gating",
        "later-release"
    };
    private static readonly HashSet<string> Statuses = new(StringComparer.Ordinal)
    {
        "Backlog",
        "Ready",
        "In Progress",
        "In Review",
        "Done",
        "Canceled"
    };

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
            if (item.GitHub.IssueNumberInvalid || item.GitHub.IssueNumber is <= 0)
            {
                errors.Add($"github.issue_number must be null or positive for '{item.Id}'.");
            }
        }
        return new(errors.Count == 0, errors);
    }

    public static IReadOnlyList<string> ValidateItem(BacklogDocument document, BacklogItem item)
    {
        var errors = new List<string>();
        if (item.Type is not BacklogItemType.Epic and not BacklogItemType.Feature)
        {
            errors.Add("type must be Epic or Feature.");
        }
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
        if (!Scopes.Contains(item.Scope))
        {
            errors.Add("scope must be mandatory-release-1, high-priority-non-gating, or later-release.");
        }
        if (!Statuses.Contains(item.Status))
        {
            errors.Add("status must be Backlog, Ready, In Progress, In Review, Done, or Canceled.");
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
        if (HasDependencyCycle(document, item.Id))
        {
            errors.Add($"dependency cycle detected for '{item.Id}'.");
        }
        return errors;
    }

    private static bool HasDependencyCycle(BacklogDocument document, string startId)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var stack = new HashSet<string>(StringComparer.Ordinal);

        bool Visit(string id)
        {
            if (stack.Contains(id))
            {
                return true;
            }
            if (!visited.Add(id))
            {
                return false;
            }

            stack.Add(id);
            var item = document.Items.FirstOrDefault(candidate => candidate.Id == id);
            if (item is not null)
            {
                foreach (var dependency in item.Dependencies)
                {
                    if (document.Items.Any(candidate => candidate.Id == dependency) &&
                        Visit(dependency))
                    {
                        return true;
                    }
                }
            }
            stack.Remove(id);
            return false;
        }

        return Visit(startId);
    }
}
