using System.Globalization;
using Certus.BacklogImporter.Models;

namespace Certus.BacklogImporter.Discovery;

public sealed record ImporterMetadataParseResult(bool IsValid, ImporterOperationMetadata? Metadata);

public static class ImporterMetadata
{
    public const string StartDelimiter = "<!-- certus-importer-meta:start -->";
    public const string EndDelimiter = "<!-- certus-importer-meta:end -->";

    public static ImporterMetadataParseResult TryParse(string? body)
    {
        if (string.IsNullOrEmpty(body))
        {
            return new(true, new ImporterOperationMetadata());
        }

        var startCount = Count(body, StartDelimiter);
        var endCount = Count(body, EndDelimiter);
        if (startCount == 0 && endCount == 0)
        {
            return new(true, new ImporterOperationMetadata());
        }

        if (startCount != 1 || endCount != 1)
        {
            return new(false, null);
        }

        var start = body.IndexOf(StartDelimiter, StringComparison.Ordinal);
        var end = body.IndexOf(EndDelimiter, start + StartDelimiter.Length, StringComparison.Ordinal);
        if (end < 0)
        {
            return new(false, null);
        }

        var metadataText = body.Substring(start + StartDelimiter.Length, end - start - StartDelimiter.Length);
        var metadata = new ImporterOperationMetadata();
        foreach (var rawLine in metadataText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.Trim();
            var separator = line.IndexOf(':');
            if (separator <= 0)
            {
                return new(false, null);
            }

            var key = line[..separator].Trim();
            var valueText = line[(separator + 1)..].Trim();
            if (!TryParseState(valueText, out var state))
            {
                return new(false, null);
            }

            switch (key)
            {
                case "issue_created": metadata.IssueCreated = state; break;
                case "issue_type": metadata.IssueType = state; break;
                case "native_priority": metadata.NativePriority = state; break;
                case "project_membership": metadata.ProjectMembership = state; break;
                case "project_status": metadata.ProjectStatus = state; break;
                case "parent_relationship": metadata.ParentRelationship = state; break;
                default: return new(false, null);
            }
        }

        return new(true, metadata);
    }

    public static string Update(string? body, ImporterOperationMetadata metadata)
    {
        var manualBody = body ?? string.Empty;
        var start = manualBody.IndexOf(StartDelimiter, StringComparison.Ordinal);
        var end = start >= 0 ? manualBody.IndexOf(EndDelimiter, start, StringComparison.Ordinal) : -1;
        if (start >= 0 && end >= 0)
        {
            manualBody = manualBody.Remove(start, end + EndDelimiter.Length - start);
        }

        var block = string.Join(Environment.NewLine,
            StartDelimiter,
            $"issue_created: {Format(metadata.IssueCreated)}",
            $"issue_type: {Format(metadata.IssueType)}",
            $"native_priority: {Format(metadata.NativePriority)}",
            $"project_membership: {Format(metadata.ProjectMembership)}",
            $"project_status: {Format(metadata.ProjectStatus)}",
            $"parent_relationship: {Format(metadata.ParentRelationship)}",
            EndDelimiter);

        return string.IsNullOrEmpty(manualBody) ? block : $"{manualBody.TrimEnd()}{Environment.NewLine}{Environment.NewLine}{block}";
    }

    private static bool TryParseState(string text, out OperationState state) =>
        Enum.TryParse(text, ignoreCase: true, out state) &&
        Enum.IsDefined(state);

    private static string Format(OperationState state) =>
        state.ToString().ToLowerInvariant();

    private static int Count(string text, string value)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }
        return count;
    }
}
