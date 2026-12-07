using Certus.BacklogImporter.Parsing;
using FluentAssertions;

namespace Certus.BacklogImporter.Tests.Validation;

public class YamlParsingTests
{
    [Fact]
    public void Load_UnknownType_Should_ParseAsUnknownForItemValidation()
    {
        const string yaml = """
            schema_version: 1
            product: Certus
            items:
              - id: E1
                type: Task
                title: Example
                description: Description
                priority: null
                scope: mandatory-release-1
                status: Backlog
                parent: null
                dependencies: []
                source: []
                github:
                  issue_number: null
            """;

        var result = BacklogYamlParser.TryLoad(yaml);

        result.Success.Should().BeTrue();
        result.Document!.Items[0].Type.Should().Be(Certus.BacklogImporter.Models.BacklogItemType.Unknown);
    }

    [Fact]
    public void Load_UnknownField_Should_ReturnStructuralError()
    {
        const string yaml = """
            schema_version: 1
            product: Certus
            unexpected: true
            items: []
            """;

        var result = BacklogYamlParser.TryLoad(yaml);

        result.Success.Should().BeFalse();
        result.Errors.Should().Contain(error => error.Contains("unexpected"));
    }

    [Fact]
    public void Load_BlockStyleDocument_Should_ParseAllRequiredItems()
    {
        const string yaml = """
            schema_version: 1
            product: Certus
            items:
              - id: E1
                type: Epic
                title: Example
                description: Description
                priority: High
                scope: mandatory-release-1
                status: Backlog
                parent: null
                dependencies: []
                source: []
                github:
                  issue_number: null
            """;

        var result = BacklogYamlParser.TryLoad(yaml);

        result.Success.Should().BeTrue();
        result.Document!.Items.Should().ContainSingle();
        result.Document.Items[0].Id.Should().Be("E1");
    }
}
