using Certus.BacklogImporter.Models;

namespace Certus.BacklogImporter.Discovery;

public sealed record ImporterMetadataParseResult(bool IsValid, ImporterOperationMetadata? Metadata);

public static class ImporterMetadata
{
    public const string StartDelimiter = "<!-- certus-importer-meta:start -->";
    public const string EndDelimiter = "<!-- certus-importer-meta:end -->";

    private const int ExpectedKeyCount = 6;

    public static ImporterMetadataParseResult TryParse(string? body)
    {
        if (string.IsNullOrEmpty(body) ||
            Count(body, StartDelimiter) != 1 ||
            Count(body, EndDelimiter) != 1)
        {
            return Invalid();
        }

        var start = body.IndexOf(StartDelimiter, StringComparison.Ordinal);
        var contentStart = start + StartDelimiter.Length;
        if (!IsLineStart(body, start) ||
            !TryGetLineBreakLength(body, contentStart, out var startLineBreakLength))
        {
            return Invalid();
        }

        contentStart += startLineBreakLength;
        var end = body.IndexOf(EndDelimiter, contentStart, StringComparison.Ordinal);
        if (end < 0 ||
            !IsLineStart(body, end) ||
            !IsLineEnd(body, end + EndDelimiter.Length))
        {
            return Invalid();
        }

        var contentEnd = end - GetPreviousLineBreakLength(body, end);
        if (contentEnd < contentStart)
        {
            return Invalid();
        }

        var lines = body[contentStart..contentEnd]
            .Split(["\r\n", "\n", "\r"], StringSplitOptions.None);
        if (lines.Length != ExpectedKeyCount)
        {
            return Invalid();
        }

        var metadata = new ImporterOperationMetadata();
        var seenKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in lines)
        {
            var separator = line.IndexOf(": ", StringComparison.Ordinal);
            if (separator <= 0 ||
                line.IndexOf(':', separator + 2) >= 0 ||
                !TryParseState(line[(separator + 2)..], out var state))
            {
                return Invalid();
            }

            var key = line[..separator];
            if (!seenKeys.Add(key))
            {
                return Invalid();
            }

            switch (key)
            {
                case "issue_created": metadata.IssueCreated = state; break;
                case "issue_type": metadata.IssueType = state; break;
                case "native_priority": metadata.NativePriority = state; break;
                case "project_membership": metadata.ProjectMembership = state; break;
                case "project_status": metadata.ProjectStatus = state; break;
                case "parent_relationship": metadata.ParentRelationship = state; break;
                default: return Invalid();
            }
        }

        return seenKeys.Count == ExpectedKeyCount
            ? new(true, metadata)
            : Invalid();
    }

    public static string Update(string? body, ImporterOperationMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);

        var issueBody = body ?? string.Empty;
        var startCount = Count(issueBody, StartDelimiter);
        var endCount = Count(issueBody, EndDelimiter);
        if (startCount == 0 && endCount == 0)
        {
            return AppendBlock(issueBody, BuildBlock(metadata, DetectLineEnding(issueBody, 0, issueBody.Length)));
        }

        var parsed = TryParse(issueBody);
        if (!parsed.IsValid)
        {
            throw new InvalidDataException("Cannot update malformed or ambiguous importer metadata.");
        }

        var start = issueBody.IndexOf(StartDelimiter, StringComparison.Ordinal);
        var end = issueBody.IndexOf(EndDelimiter, start + StartDelimiter.Length, StringComparison.Ordinal);
        var lineEnding = DetectLineEnding(issueBody, start, end) ?? Environment.NewLine;
        var replacement = BuildBlock(metadata, lineEnding);

        return string.Concat(
            issueBody.AsSpan(0, start),
            replacement,
            issueBody.AsSpan(end + EndDelimiter.Length));
    }

    private static string BuildBlock(ImporterOperationMetadata metadata, string? lineEnding)
    {
        var newline = lineEnding ?? Environment.NewLine;
        return string.Join(newline,
            StartDelimiter,
            $"issue_created: {Format(metadata.IssueCreated)}",
            $"issue_type: {Format(metadata.IssueType)}",
            $"native_priority: {Format(metadata.NativePriority)}",
            $"project_membership: {Format(metadata.ProjectMembership)}",
            $"project_status: {Format(metadata.ProjectStatus)}",
            $"parent_relationship: {Format(metadata.ParentRelationship)}",
            EndDelimiter);
    }

    private static string AppendBlock(string body, string block)
    {
        if (body.Length == 0)
        {
            return block;
        }

        var ending = GetTrailingLineEnding(body);
        if (ending is not null)
        {
            return string.Concat(body, ending, block);
        }

        var newline = DetectLineEnding(body, 0, body.Length) ?? Environment.NewLine;
        return string.Concat(body, newline, newline, block);
    }

    private static ImporterMetadataParseResult Invalid() => new(false, null);

    private static bool TryParseState(string text, out OperationState state)
    {
        switch (text)
        {
            case "pending": state = OperationState.Pending; return true;
            case "completed": state = OperationState.Completed; return true;
            case "failed": state = OperationState.Failed; return true;
            case "conflict": state = OperationState.Conflict; return true;
            default:
                state = default;
                return false;
        }
    }

    private static string Format(OperationState state) =>
        state switch
        {
            OperationState.Pending => "pending",
            OperationState.Completed => "completed",
            OperationState.Failed => "failed",
            OperationState.Conflict => "conflict",
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown importer operation state.")
        };

    private static bool IsLineStart(string text, int index) =>
        index == 0 || text[index - 1] is '\r' or '\n';

    private static bool IsLineEnd(string text, int index) =>
        index == text.Length || text[index] is '\r' or '\n';

    private static bool TryGetLineBreakLength(string text, int index, out int length)
    {
        if (index >= text.Length)
        {
            length = 0;
            return false;
        }

        if (text[index] == '\r')
        {
            length = index + 1 < text.Length && text[index + 1] == '\n' ? 2 : 1;
            return true;
        }

        if (text[index] == '\n')
        {
            length = 1;
            return true;
        }

        length = 0;
        return false;
    }

    private static int GetPreviousLineBreakLength(string text, int index)
    {
        if (index > 1 && text[index - 1] == '\n' && text[index - 2] == '\r')
        {
            return 2;
        }

        return index > 0 && text[index - 1] is '\r' or '\n' ? 1 : 0;
    }

    private static string? DetectLineEnding(string text, int start, int end)
    {
        for (var index = start; index < end; index++)
        {
            if (text[index] == '\r')
            {
                return index + 1 < end && text[index + 1] == '\n' ? "\r\n" : "\r";
            }

            if (text[index] == '\n')
            {
                return "\n";
            }
        }

        return null;
    }

    private static string? GetTrailingLineEnding(string text)
    {
        if (text.EndsWith("\r\n", StringComparison.Ordinal))
        {
            return "\r\n";
        }

        if (text.EndsWith('\r'))
        {
            return "\r";
        }

        return text.EndsWith('\n') ? "\n" : null;
    }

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
