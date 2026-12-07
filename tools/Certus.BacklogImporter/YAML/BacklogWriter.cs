using YamlDotNet.RepresentationModel;

namespace Certus.BacklogImporter.YAML;

public sealed class BacklogWriter : IBacklogWriter
{
    public void ReplaceIssueNumber(string path, string itemId, int issueNumber)
    {
        if (issueNumber <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(issueNumber));
        }

        var original = File.ReadAllText(path);
        var stream = new YamlStream();
        try
        {
            using var reader = new StringReader(original);
            stream.Load(reader);
        }
        catch (Exception ex)
        {
            throw new InvalidDataException("Unsupported or malformed YAML scalar representation.", ex);
        }

        var root = stream.Documents.Single().RootNode as YamlMappingNode
            ?? throw new InvalidDataException("The backlog YAML root must be a mapping.");
        var items = root.Children
            .Where(pair => pair.Key is YamlScalarNode scalar && scalar.Value == "items")
            .Select(pair => pair.Value)
            .OfType<YamlSequenceNode>()
            .Single();

        YamlMappingNode? target = null;
        foreach (var item in items.Children.OfType<YamlMappingNode>())
        {
            var id = item.Children
                .Where(pair => pair.Key is YamlScalarNode scalar && scalar.Value == "id")
                .Select(pair => pair.Value)
                .OfType<YamlScalarNode>()
                .SingleOrDefault()?.Value;
            if (id == itemId)
            {
                if (target is not null)
                {
                    throw new InvalidDataException($"Duplicate item id '{itemId}'.");
                }
                target = item;
            }
        }
        if (target is null)
        {
            throw new InvalidDataException($"Item id '{itemId}' was not found.");
        }

        var github = target.Children
            .Where(pair => pair.Key is YamlScalarNode scalar && scalar.Value == "github")
            .Select(pair => pair.Value)
            .OfType<YamlMappingNode>()
            .SingleOrDefault()
            ?? throw new InvalidDataException($"Item '{itemId}' has no github mapping.");
        var issueNodes = github.Children
            .Where(pair => pair.Key is YamlScalarNode scalar && scalar.Value == "issue_number")
            .Select(pair => pair.Value)
            .OfType<YamlScalarNode>()
            .ToArray();
        if (issueNodes.Length != 1)
        {
            throw new InvalidDataException($"Item '{itemId}' must contain exactly one issue_number scalar.");
        }
        var issueNode = issueNodes[0];
        if (issueNode.Style is YamlDotNet.Core.ScalarStyle.Folded or YamlDotNet.Core.ScalarStyle.Literal)
        {
            throw new InvalidDataException("Multiline issue_number scalars are unsupported.");
        }

        var lines = original.Replace("\r\n", "\n").Split('\n');
        var itemIndex = -1;
        var lineIssueCount = 0;
        var inTarget = false;
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].Contains($"- id: {itemId}", StringComparison.Ordinal))
            {
                itemIndex = i;
                inTarget = true;
                continue;
            }
            if (inTarget && i > itemIndex && lines[i].StartsWith("  - id:", StringComparison.Ordinal))
            {
                inTarget = false;
            }
            if (inTarget && lines[i].TrimStart().StartsWith("issue_number:", StringComparison.Ordinal))
            {
                lineIssueCount++;
                if (lineIssueCount == 1)
                {
                    var indent = lines[i][..(lines[i].Length - lines[i].TrimStart().Length)];
                    lines[i] = $"{indent}issue_number: {issueNumber}";
                }
            }
        }
        if (lineIssueCount != 1)
        {
            throw new InvalidDataException($"Item '{itemId}' must contain exactly one issue_number line.");
        }

        var replacement = original.Contains("\r\n", StringComparison.Ordinal)
            ? string.Join("\r\n", lines)
            : string.Join("\n", lines);
        var directory = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(directory))
        {
            throw new InvalidDataException("Backlog path must include a directory.");
        }
        var temp = Path.Combine(directory, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        File.WriteAllText(temp, replacement);
        try
        {
            ReplaceOrMove(temp, path);
        }
        catch
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
            throw;
        }
    }

    private static void ReplaceOrMove(string source, string destination)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.Move(source, destination, true);
            return;
        }

        try
        {
            File.Replace(source, destination, null);
            return;
        }
        catch (IOException)
        {
            // Some Windows volumes or antivirus filters reject File.Replace.
            // Fall back to same-directory copy-and-rename without reserializing.
        }

        var backup = $"{destination}.{Guid.NewGuid():N}.bak";
        File.Move(destination, backup);
        try
        {
            File.Move(source, destination);
            if (!File.ReadAllText(destination).Contains("issue_number:", StringComparison.Ordinal))
            {
                throw new IOException("Replacement verification failed.");
            }
            File.Delete(backup);
        }
        catch
        {
            if (File.Exists(destination))
            {
                File.Delete(destination);
            }
            if (File.Exists(backup))
            {
                File.Move(backup, destination);
            }
            throw;
        }
    }
}
