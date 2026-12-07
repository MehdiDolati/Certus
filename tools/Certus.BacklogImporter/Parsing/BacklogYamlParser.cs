using Certus.BacklogImporter.Models;
using YamlDotNet.RepresentationModel;

namespace Certus.BacklogImporter.Parsing;

public sealed record BacklogParseResult(bool Success, BacklogDocument? Document, IReadOnlyList<string> Errors);

public static class BacklogYamlParser
{
    private static readonly HashSet<string> DocumentKeys = new(StringComparer.Ordinal) { "schema_version", "product", "items" };
    private static readonly HashSet<string> ItemKeys = new(StringComparer.Ordinal)
    {
        "id", "type", "title", "description", "priority", "scope", "status", "parent", "dependencies", "source", "github"
    };

    public static BacklogParseResult TryLoad(string yaml)
    {
        var errors = new List<string>();
        try
        {
            var stream = new YamlStream();
            using var reader = new StringReader(yaml);
            stream.Load(reader);
            if (stream.Documents.Count != 1 ||
                stream.Documents[0].RootNode is not YamlMappingNode root)
            {
                return new(false, null, ["The YAML root must be a single mapping."]);
            }

            foreach (var (key, _) in root.Children)
            {
                if (key is YamlScalarNode scalar && !DocumentKeys.Contains(scalar.Value ?? string.Empty))
                {
                    errors.Add($"Unknown document field '{scalar.Value}'.");
                }
            }

            var schemaNode = GetScalar(root, "schema_version");
            var productNode = GetScalar(root, "product");
            var itemsNode = GetSequence(root, "items");
            var schema = int.TryParse(schemaNode?.Value, out var parsedSchema) ? parsedSchema : 0;
            var product = productNode?.Value ?? string.Empty;

            var items = new List<BacklogItem>();
            if (itemsNode is not null)
            {
                foreach (var itemNode in itemsNode.Children)
                {
                    if (itemNode is not YamlMappingNode mapping)
                    {
                        errors.Add("Each backlog item must be a mapping.");
                        continue;
                    }

                    foreach (var (key, _) in mapping.Children)
                    {
                        if (key is YamlScalarNode scalar && !ItemKeys.Contains(scalar.Value ?? string.Empty))
                        {
                            errors.Add($"Unknown item field '{scalar.Value}'.");
                        }
                    }

                    var typeText = GetScalar(mapping, "type")?.Value;
                    var item = new BacklogItem
                    {
                        Id = GetScalar(mapping, "id")?.Value ?? string.Empty,
                        Type = Enum.TryParse<BacklogItemType>(typeText, ignoreCase: true, out var type) &&
                               type is BacklogItemType.Epic or BacklogItemType.Feature
                            ? type
                            : BacklogItemType.Unknown,
                        Title = GetScalar(mapping, "title")?.Value ?? string.Empty,
                        Description = GetScalar(mapping, "description")?.Value ?? string.Empty,
                        Priority = GetScalar(mapping, "priority")?.Value is { } priority && priority != "null" ? priority : null,
                        Scope = GetScalar(mapping, "scope")?.Value ?? string.Empty,
                        Status = GetScalar(mapping, "status")?.Value ?? string.Empty,
                        Parent = GetScalar(mapping, "parent")?.Value is { } parent && parent != "null" ? parent : null,
                        Dependencies = GetSequenceStrings(mapping, "dependencies"),
                        Source = GetSequenceStrings(mapping, "source"),
                        GitHub = ParseGitHub(mapping)
                    };
                    items.Add(item);
                }
            }

            var document = new BacklogDocument { SchemaVersion = schema, Product = product, Items = items.ToArray() };
            return new(errors.Count == 0, errors.Count == 0 ? document : null, errors);
        }
        catch (Exception ex)
        {
            return new(false, null, [$"YAML parse error: {ex.Message}"]);
        }
    }

    public static BacklogParseResult TryLoadFile(string path) =>
        TryLoad(File.ReadAllText(path));

    private static GitHubMapping ParseGitHub(YamlMappingNode item)
    {
        if (GetMapping(item, "github") is not { } github)
        {
            return new GitHubMapping();
        }

        var value = GetScalar(github, "issue_number")?.Value;
        if (string.IsNullOrWhiteSpace(value) || value == "null")
        {
            return new GitHubMapping();
        }
        if (!int.TryParse(value, out var number) || number <= 0)
        {
            return new GitHubMapping { IssueNumberInvalid = true };
        }
        return new GitHubMapping
        {
            IssueNumber = number
        };
    }

    private static YamlScalarNode? GetScalar(YamlMappingNode mapping, string key)
    {
        var node = mapping.Children.FirstOrNull(pair => pair.Key is YamlScalarNode scalar &&
            scalar.Value == key).Value;
        return node as YamlScalarNode;
    }

    private static YamlSequenceNode? GetSequence(YamlMappingNode mapping, string key) =>
        mapping.Children.FirstOrNull(pair => pair.Key is YamlScalarNode scalar &&
            scalar.Value == key).Value as YamlSequenceNode;

    private static YamlMappingNode? GetMapping(YamlMappingNode mapping, string key) =>
        mapping.Children.FirstOrNull(pair => pair.Key is YamlScalarNode scalar &&
            scalar.Value == key).Value as YamlMappingNode;

    private static string[] GetSequenceStrings(YamlMappingNode mapping, string key)
    {
        var sequence = GetSequence(mapping, key);
        return sequence?.Children.OfType<YamlScalarNode>().Select(node => node.Value ?? string.Empty).ToArray() ?? [];
    }
}

internal static class MappingExtensions
{
    public static KeyValuePair<YamlNode, YamlNode> FirstOrNull(
        this IEnumerable<KeyValuePair<YamlNode, YamlNode>> values,
        Func<KeyValuePair<YamlNode, YamlNode>, bool> predicate)
    {
        foreach (var value in values)
        {
            if (predicate(value))
            {
                return value;
            }
        }

        return default;
    }
}
