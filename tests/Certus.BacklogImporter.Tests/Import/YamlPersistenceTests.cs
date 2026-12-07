using System.Text;
using Certus.BacklogImporter.YAML;
using FluentAssertions;

namespace Certus.BacklogImporter.Tests.Import;

public class YamlPersistenceTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory().FullName;
    private string BacklogPath => Path.Combine(_directory, "backlog.yaml");

    [Fact]
    public void ReplaceIssueNumber_PlainBlockScalar_Should_PreserveOtherText()
    {
        var original = "# comment\r\nitems:\r\n  - id: E1\r\n    title: Example\r\n    github:\r\n      issue_number: null\r\n";
        File.WriteAllText(BacklogPath, original);

        var writer = new BacklogWriter();
        writer.ReplaceIssueNumber(BacklogPath, "E1", 42);

        File.ReadAllText(BacklogPath).Should().Be(original.Replace("null", "42", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("E1", "null", "42", false)]
    [InlineData("E1.1", "'null'", "'42'", true)]
    [InlineData("E13", "null", "42", true)]
    [InlineData("E13.1", "\"null\"", "\"42\"", false)]
    public void ReplaceIssueNumber_PrefixedIds_Should_ChangeOnlyExactMapping(
        string itemId, string previousScalar, string expectedScalar, bool hasBom)
    {
        var original = "# café 🚀\r\nitems:\n"
                     + "  - id: E1 # epic\r\n    example:\n      issue_number: 108 # unrelated key\r\n"
                     + "    github:\n      issue_number: null  # <E1>\r\n"
                     + "  - title: First child\r\n    id: 'E1.1'\n    github:\r\n      'issue_number': 'null'  # <E1.1>\n"
                     + "  - id: E1.2\n    github:\n      issue_number: null  # <E1.2>\n"
                     + "  - id: E2\n    github:\r\n      issue_number: 22  # <E2>\r\n"
                     + "  - id: E13\r\n    github:\n      issue_number: null  # <E13>\n"
                     + "  - id: E13.1\n    github:\n      issue_number: \"null\"  # <E13.1>";
        var expected = original.Replace(
            $"{previousScalar}  # <{itemId}>", $"{expectedScalar}  # <{itemId}>", StringComparison.Ordinal);
        var encoding = new UTF8Encoding(hasBom);
        File.WriteAllText(BacklogPath, original, encoding);

        new BacklogWriter().ReplaceIssueNumber(BacklogPath, itemId, 42);

        File.ReadAllBytes(BacklogPath).Should().Equal(encoding.GetPreamble().Concat(encoding.GetBytes(expected)));
    }

    [Theory]
    [InlineData("items:\n  - id: E1\n    github:\n      issue_number: *mapping\n")]
    [InlineData("example: &mapping null\nitems:\n  - id: E1\n    github:\n      issue_number: *mapping\n")]
    [InlineData("items:\n  - id: E1\n    github:\n      issue_number: null\n      issue_number: 5\n")]
    [InlineData("items:\n  - id: E1\n    github:\n      issue_number: null\n  - id: E1\n    github:\n      issue_number: null\n")]
    [InlineData("items:\n  - id: E1\n    github:\n      issue_number:\n")]
    [InlineData("items:\n  - id: E1\n    github: { issue_number: null }\n")]
    [InlineData("items:\n  - id: E1\n    github:\n      issue_number: \"nu\n        ll\"\n")]
    public void ReplaceIssueNumber_UnsupportedOrAmbiguousScalar_Should_LeaveFileUnchanged(string original)
    {
        File.WriteAllText(BacklogPath, original);
        var writer = new BacklogWriter();

        var action = () => writer.ReplaceIssueNumber(BacklogPath, "E1", 42);

        action.Should().Throw<InvalidDataException>();
        File.ReadAllText(BacklogPath).Should().Be(original);
    }

    public void Dispose() => Directory.Delete(_directory, true);
}
