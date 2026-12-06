namespace Certus.BacklogImporter.Models;

public static class StableIdentityMarker
{
    public static string Format(string immutableId)
    {
        if (string.IsNullOrWhiteSpace(immutableId))
        {
            throw new ArgumentException("Immutable ID must not be empty.", nameof(immutableId));
        }

        return $"<!-- certus-backlog-id: {immutableId} -->";
    }

    public static bool TryParse(string body, out string[] ids)
    {
        ids = [];
        if (string.IsNullOrEmpty(body))
        {
            return false;
        }

        var matches = new System.Text.RegularExpressions.Regex(
            @"<!-- certus-backlog-id: ([A-Za-z0-9][A-Za-z0-9._-]*) -->",
            System.Text.RegularExpressions.RegexOptions.Compiled);
        ids = matches.Matches(body).Select(match => match.Groups[1].Value).Distinct(StringComparer.Ordinal).ToArray();
        return ids.Length > 0;
    }
}
