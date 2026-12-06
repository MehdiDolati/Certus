using Certus.BacklogImporter.YAML;
using FluentAssertions;

namespace Certus.BacklogImporter.Tests.Import;

public class YamlPersistenceTests
{
    [Fact]
    public void ReplaceIssueNumber_PlainBlockScalar_Should_PreserveOtherText()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "backlog.yaml");
        var original = "# comment\r\nitems:\r\n  - id: E1\r\n    title: Example\r\n    github:\r\n      issue_number: null\r\n";
        File.WriteAllText(path, original);

        var writer = new BacklogWriter();
        writer.ReplaceIssueNumber(path, "E1", 42);

        var updated = File.ReadAllText(path);
        updated.Should().Contain("# comment");
        updated.Should().Contain("issue_number: 42");
        updated.Should().NotContain("issue_number: null");

        Directory.Delete(directory, true);
    }

    [Fact]
    public void ReplaceIssueNumber_AliasOrDuplicate_Should_RejectSafely()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "backlog.yaml");
        var original = "items:\n  - id: E1\n    github:\n      issue_number: *mapping\n";
        File.WriteAllText(path, original);
        var writer = new BacklogWriter();

        var action = () => writer.ReplaceIssueNumber(path, "E1", 42);

        action.Should().Throw<InvalidDataException>();
        File.ReadAllText(path).Should().Be(original);

        Directory.Delete(directory, true);
    }
}
