namespace Certus.BacklogImporter.Models;

public static class StableIdentityMarker
{
    private const string Prefix = "<!-- certus-backlog-id: ";
    private const string Suffix = " -->";

    public static string Format(string immutableId)
    {
        if (string.IsNullOrWhiteSpace(immutableId))
        {
            throw new ArgumentException("Immutable ID must not be empty.", nameof(immutableId));
        }

        if (immutableId.Contains(Suffix, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Immutable ID must not contain the marker closing delimiter.",
                nameof(immutableId));
        }

        return $"{Prefix}{immutableId}{Suffix}";
    }

    public static bool TryParse(string body, out string[] ids)
    {
        ids = [];
        if (string.IsNullOrEmpty(body))
        {
            return false;
        }

        var parsedIds = new List<string>();
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        var searchIndex = 0;

        while ((searchIndex = body.IndexOf(Prefix, searchIndex, StringComparison.Ordinal)) >= 0)
        {
            var idStart = searchIndex + Prefix.Length;
            var suffixIndex = body.IndexOf(Suffix, idStart, StringComparison.Ordinal);
            if (suffixIndex < 0)
            {
                break;
            }

            var id = body[idStart..suffixIndex];
            if (!string.IsNullOrWhiteSpace(id) && seenIds.Add(id))
            {
                parsedIds.Add(id);
            }

            searchIndex = suffixIndex + Suffix.Length;
        }

        ids = parsedIds.ToArray();
        return ids.Length > 0;
    }
}
