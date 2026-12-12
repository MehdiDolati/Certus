using System.Globalization;
using System.Text.Json;

namespace Certus.CoverageVerifier;

internal static class CoverageExceptions
{
    internal static (HashSet<CoveragePoint> Points, IReadOnlyList<string> Approvals) Resolve(
        string path, IReadOnlyDictionary<string, string> sources, IReadOnlyDictionary<string, Dictionary<CoveragePoint, int>> inventory)
    {
        using var ledger = StrictJson.Parse(File.ReadAllText(path), "coverage exception ledger");
        var root = StrictJson.Shape(ledger.RootElement, "exception ledger", "exceptions");
        var applied = new List<string>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var points = new HashSet<CoveragePoint>();
        foreach (var entry in StrictJson.Items(root["exceptions"], "exceptions"))
        {
            var record = StrictJson.Shape(entry, "exception", "id", "module", "document", "sourceSha256", "type", "method",
                "selector", "category", "rationale", "evidence", "approval");
            string Text(string name) => StrictJson.Text(record[name], name);
            var id = Text("id");
            if (!ids.Add(id))
                throw new InvalidDataException($"Duplicate coverage exception ID: {id}.");
            var module = Text("module");
            var document = Text("document");
            var type = Text("type");
            var method = Text("method");
            if (Text("category") is not ("generated" or "unreachable" or "inert-placeholder"))
                throw new InvalidDataException($"Unknown coverage exception category for {id}.");
            _ = Text("rationale");
            _ = Text("evidence");
            var approval = StrictJson.Shape(record["approval"], $"approval for {id}", "reviewer", "date", "reference");
            _ = StrictJson.Text(approval["reviewer"], $"reviewer approval for {id}");
            _ = StrictJson.Text(approval["reference"], $"approval reference for {id}");
            if (!DateOnly.TryParseExact(StrictJson.Text(approval["date"], "approval date"), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out _))
                throw new InvalidDataException($"Invalid approval date for {id}.");
            if (!sources.TryGetValue(document, out var fingerprint) || !ScopedCoverageVerifier.SameHash(fingerprint, Text("sourceSha256")))
                throw new InvalidDataException($"Stale or unknown source fingerprint for exception {id}.");
            if (!inventory.TryGetValue(module, out var layer))
                throw new InvalidDataException($"Unknown module in exception {id}: {module}.");
            var member = layer.Keys.Where(point => point.Type == type && point.Method == method).ToArray();
            var selector = StrictJson.Properties(record["selector"], $"selector for {id}").ToDictionary(property => property.Name, property => property.Value);
            if (!selector.TryGetValue("kind", out var kind))
                throw new InvalidDataException($"Missing selector kind for {id}.");

            var selected = ResolveSelector(StrictJson.Text(kind, "selector kind"));
            if (selected.Count == 0 || selected.Any(point => !layer.ContainsKey(point)))
                throw new InvalidDataException($"Unknown or stale point selector for {id}.");
            if (selected.Any(point => points.Contains(point)))
                throw new InvalidDataException($"Coverage exceptions overlap at {id}.");
            points.UnionWith(selected);
            applied.Add(id);

            HashSet<CoveragePoint> ResolveSelector(string selectorKind)
            {
                CoveragePoint Line(JsonElement line) => new(module, document, type, method, StrictJson.Integer(line, "line", 1), null);
                CoveragePoint Branch(Dictionary<string, JsonElement> branch) => new(module, document, type, method,
                    StrictJson.Integer(branch["line"], "branch line", 1), new BranchCoordinates(StrictJson.Integer(branch["offset"], "offset"),
                        StrictJson.Integer(branch["endOffset"], "end offset"), StrictJson.Integer(branch["path"], "path"),
                        StrictJson.Integer(branch["ordinal"], "ordinal")));
                switch (selectorKind)
                {
                    case "line":
                        return [Line(StrictJson.Shape(record["selector"], $"line selector for {id}", "kind", "line")["line"])];
                    case "branch":
                        return [Branch(StrictJson.Shape(record["selector"], $"branch selector for {id}", "kind", "line", "offset", "endOffset", "path", "ordinal"))];
                    case "member":
                        var expected = StrictJson.Shape(record["selector"], $"member selector for {id}", "kind", "lines", "branches");
                        var reviewed = StrictJson.Items(expected["lines"], "reviewed lines").Select(Line).Concat(
                            StrictJson.Items(expected["branches"], "reviewed branches").Select(branch =>
                                Branch(StrictJson.Shape(branch, "reviewed branch", "line", "offset", "endOffset", "path", "ordinal")))).ToArray();
                        var exact = reviewed.ToHashSet();
                        if (exact.Count != reviewed.Length || !exact.SetEquals(member))
                            throw new InvalidDataException($"The reviewed member point selector for {id} is stale or ambiguous.");
                        return exact;
                    default:
                        throw new InvalidDataException($"Unknown selector kind for {id}: {selectorKind}.");
                }
            }
        }
        return (points, applied);
    }
}
