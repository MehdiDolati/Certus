using Certus.BacklogImporter.Parsing;
using Certus.BacklogImporter.Validation;
using Certus.BacklogImporter.Import;
using Certus.BacklogImporter.Models;
using FluentAssertions;

namespace Certus.BacklogImporter.Tests.Import;

public class PreviewTests
{
    [Fact]
    public void StructuralValidation_InvalidDocument_Should_FailProcessValidation()
    {
        var result = BacklogYamlParser.TryLoad("schema_version: 2\nproduct: Wrong\nitems: []");
        result.Success.Should().BeTrue();
        var validation = BacklogValidator.ValidateStructural(result.Document!);
        validation.IsStructuralValid.Should().BeFalse();
    }

    [Fact]
    public void CliOptions_Overrides_Should_PreserveDefaultsAndOverrides()
    {
        var result = CliOptions.Parse(
            ["--backlog", "custom.yaml", "--repository", "Owner/Repo", "--project", "Roadmap"],
            "preview");

        result.IsValid.Should().BeTrue();
        result.Backlog.Should().Be("custom.yaml");
        result.Repository.Should().Be("Owner/Repo");
        result.Project.Should().Be("Roadmap");
    }

    [Theory]
    [InlineData(ReadOutcome.NotFound, "was not found")]
    [InlineData(ReadOutcome.Inaccessible, "inaccessible or unauthorized")]
    [InlineData(ReadOutcome.Ambiguous, "ambiguous")]
    [InlineData(ReadOutcome.ApiFailure, "failed")]
    public void EnvironmentFailure_DistinctOutcomes_Should_PreservePreviewError(
        ReadOutcome outcome,
        string expectedText)
    {
        var result = outcome switch
        {
            ReadOutcome.NotFound => ReadResult<GitHubEnvironment>.NotFound("Project missing."),
            ReadOutcome.Inaccessible => ReadResult<GitHubEnvironment>.Inaccessible("Access denied."),
            ReadOutcome.Ambiguous => ReadResult<GitHubEnvironment>.Ambiguous("Duplicate title."),
            ReadOutcome.ApiFailure => ReadResult<GitHubEnvironment>.ApiFailure("GraphQL read failed."),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome))
        };

        var message = PreviewCommand.FormatEnvironmentFailure(result, "Certus");

        message.Should().Contain(expectedText);
    }
}
