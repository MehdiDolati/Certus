using System.Globalization;
using System.Text.Json;

namespace Certus.CoverageVerifier;

internal sealed record BranchCoordinates(int Offset, int EndOffset, int Path, int Ordinal);

internal sealed record CoveragePoint(string Module, string Document, string Type, string Method, int Line, BranchCoordinates? Branch)
{
    public override string ToString() => Branch is null
        ? $"{Document}:{Line} {Method} (line)"
        : $"{Document}:{Line} {Method} (branch {Branch.Offset}->{Branch.EndOffset}, path {Branch.Path}, ordinal {Branch.Ordinal})";
}

internal static class NativeCoverage
{
    internal static Dictionary<string, Dictionary<CoveragePoint, int>> Parse(string json, string sourceRoot)
    {
        using var report = StrictJson.Parse(json, "coverage JSON");
        var modules = new Dictionary<string, Dictionary<CoveragePoint, int>>(StringComparer.Ordinal);
        foreach (var module in StrictJson.Properties(report.RootElement, "modules"))
        {
            if (module.Name.Contains('/') || module.Name.Contains('\\') || !module.Name.EndsWith(".dll", StringComparison.Ordinal))
                throw new InvalidDataException($"Invalid coverage JSON module: {module.Name}.");

            var points = new Dictionary<CoveragePoint, int>();
            var documents = new HashSet<string>(StringComparer.Ordinal);
            foreach (var document in StrictJson.Properties(module.Value, module.Name))
            {
                var path = SourcePath.Relative(sourceRoot, document.Name);
                if (!documents.Add(path))
                    throw new InvalidDataException($"Document collision after normalization in {module.Name}: {path}.");

                foreach (var type in StrictJson.Properties(document.Value, path))
                foreach (var method in StrictJson.Properties(type.Value, type.Name))
                {
                    var member = StrictJson.Shape(method.Value, method.Name, "Lines", "Branches");
                    foreach (var line in StrictJson.Properties(member["Lines"], method.Name))
                    {
                        if (!int.TryParse(line.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number <= 0 ||
                            line.Name != number.ToString(CultureInfo.InvariantCulture))
                            throw new InvalidDataException($"Invalid coverage JSON line in {method.Name}: {line.Name}.");
                        Add(new CoveragePoint(module.Name, path, type.Name, method.Name, number, null), StrictJson.Integer(line.Value, "line hits"));
                    }

                    foreach (var branch in StrictJson.Items(member["Branches"], method.Name))
                    {
                        var coordinates = StrictJson.Shape(branch, method.Name, "Line", "Offset", "EndOffset", "Path", "Ordinal", "Hits");
                        int Number(string field, int minimum = 0) => StrictJson.Integer(coordinates[field], field, minimum);
                        var key = new BranchCoordinates(Number("Offset"), Number("EndOffset"), Number("Path"), Number("Ordinal"));
                        Add(new CoveragePoint(module.Name, path, type.Name, method.Name, Number("Line", 1), key), Number("Hits"));
                    }
                }
            }
            modules.Add(module.Name, points);

            void Add(CoveragePoint point, int hits)
            {
                if (!points.TryAdd(point, hits))
                    throw new InvalidDataException($"Duplicate coverage JSON point in {module.Name}: {point}.");
            }
        }
        return modules;
    }
}

internal static class SourcePath
{
    internal static string Relative(string root, string path)
    {
        if (Path.IsPathFullyQualified(path))
            path = Path.GetRelativePath(root, path);

        var relative = path.Replace('\\', '/');
        if (relative.IndexOfAny([':', '\0']) >= 0 || relative.Split('/').Any(part => part is "" or "." or ".."))
            throw new InvalidDataException($"Source document is not inside the verified repository: {path}.");
        return relative;
    }

    internal static string Absolute(string root, string canonicalPath)
    {
        if (Relative(root, canonicalPath) != canonicalPath)
            throw new InvalidDataException($"Expected a canonical repository-relative source path: {canonicalPath}.");
        return Path.Combine(root, canonicalPath);
    }
}

internal static class StrictJson
{
    internal static JsonDocument Parse(string json, string description)
    {
        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"Invalid {description}: {error.Message}", error);
        }
    }

    internal static IEnumerable<JsonProperty> Properties(JsonElement element, string context)
    {
        if (element.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException($"Expected a JSON object for {context}.");

        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            if (string.IsNullOrWhiteSpace(property.Name) || !keys.Add(property.Name))
                throw new InvalidDataException($"Empty or duplicate JSON key '{property.Name}' in {context}.");
            yield return property;
        }
    }

    internal static Dictionary<string, JsonElement> Shape(JsonElement element, string context, params string[] fields)
    {
        var properties = Properties(element, context).ToDictionary(item => item.Name, item => item.Value, StringComparer.Ordinal);
        if (properties.Count != fields.Length || fields.Any(field => !properties.ContainsKey(field)))
            throw new InvalidDataException($"Invalid JSON fields for {context}; expected {string.Join(", ", fields)}.");
        return properties;
    }

    internal static JsonElement.ArrayEnumerator Items(JsonElement element, string context) => element.ValueKind == JsonValueKind.Array
        ? element.EnumerateArray()
        : throw new InvalidDataException($"Expected a JSON array for {context}.");

    internal static int Integer(JsonElement element, string field, int minimum = 0) =>
        element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var value) && value >= minimum
            ? value
            : throw new InvalidDataException($"Invalid point coordinate or hit count for {field}.");

    internal static string Text(JsonElement element, string field) =>
        element.ValueKind == JsonValueKind.String && element.GetString() is { } value && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new InvalidDataException($"Missing or invalid {field}.");
}
