using Certus.BacklogImporter.Discovery;
using Certus.BacklogImporter.Models;

namespace Certus.BacklogImporter.Import;

public static class IssueMapper
{
    public static string MapBody(BacklogItem item)
    {
        var dependencies = item.Dependencies.Length == 0
            ? "None"
            : string.Join(", ", item.Dependencies);
        var sources = item.Source.Length == 0
            ? "None"
            : string.Join("\n", item.Source.Select(source => $"- {source}"));

        var body = string.Join("\n",
            StableIdentityMarker.Format(item.Id),
            "",
            item.Description,
            "",
            "## Dependencies",
            dependencies,
            "",
            "## Scope",
            item.Scope,
            "",
            "## Sources",
            sources,
            "");
        return ImporterMetadata.Update(body, new ImporterOperationMetadata());
    }
}
