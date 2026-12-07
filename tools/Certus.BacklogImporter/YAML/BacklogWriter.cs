using System.Globalization;
using System.Text;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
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

        string original;
        Encoding encoding;
        using (var reader = new StreamReader(path, new UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: true))
        {
            original = reader.ReadToEnd();
            encoding = reader.CurrentEncoding;
        }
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
        if (items.Style == SequenceStyle.Flow || target.Style == MappingStyle.Flow || github.Style == MappingStyle.Flow ||
            !items.Anchor.IsEmpty || !target.Anchor.IsEmpty || !github.Anchor.IsEmpty || !issueNode.Anchor.IsEmpty || !issueNode.Tag.IsEmpty)
        {
            throw new InvalidDataException("The issue_number scalar must be defined directly in a block-style item mapping without aliases or tags.");
        }

        var start = issueNode.Start.Index;
        var end = issueNode.End.Index;
        if (issueNode.Style is not (ScalarStyle.Plain or ScalarStyle.SingleQuoted or ScalarStyle.DoubleQuoted) ||
            issueNode.Start.Line != issueNode.End.Line || start < 0 || end > original.Length || start >= end)
        {
            throw new InvalidDataException("The issue_number scalar must have a non-empty, single-line source span.");
        }
        if (issueNode.Style is ScalarStyle.SingleQuoted or ScalarStyle.DoubleQuoted)
        {
            start++;
            end--;
        }

        var replacement = original[..(int)start] + issueNumber.ToString(CultureInfo.InvariantCulture) + original[(int)end..];
        var directory = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(directory))
        {
            throw new InvalidDataException("Backlog path must include a directory.");
        }
        var temp = Path.Combine(directory, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temp, replacement, encoding);
            ReplaceOrMove(temp, path, replacement);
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

    private static void ReplaceOrMove(string source, string destination, string replacement)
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
            if (!string.Equals(File.ReadAllText(destination), replacement, StringComparison.Ordinal))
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
