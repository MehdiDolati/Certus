using Certus.BacklogImporter.Models;
using FluentAssertions;

namespace Certus.BacklogImporter.Tests.Models;

public class ModelTests
{
    [Fact]
    public void StableIdentityMarker_Format_Should_UseExactDelimitedMarker()
    {
        StableIdentityMarker.Format("E1.2").Should().Be("<!-- certus-backlog-id: E1.2 -->");
    }

    [Fact]
    public void ImporterOperationMetadata_Defaults_Should_PreserveIndependentStates()
    {
        var metadata = new ImporterOperationMetadata();

        metadata.IssueCreated.Should().Be(OperationState.Pending);
        metadata.IssueType.Should().Be(OperationState.Pending);
        metadata.NativePriority.Should().Be(OperationState.Pending);
        metadata.ProjectMembership.Should().Be(OperationState.Pending);
        metadata.ProjectStatus.Should().Be(OperationState.Pending);
        metadata.ParentRelationship.Should().Be(OperationState.Pending);
    }

    [Fact]
    public void BacklogDocument_ValidShape_Should_PreserveItemsAndIssueMappings()
    {
        var item = new BacklogItem
        {
            Id = "E1",
            Type = BacklogItemType.Epic,
            Title = "Epic",
            Description = "Description",
            Scope = "mandatory-release-1",
            Status = "Backlog",
            Source = [],
            GitHub = new GitHubMapping()
        };
        var document = new BacklogDocument { SchemaVersion = 1, Product = "Certus", Items = [item] };

        document.Items.Should().ContainSingle();
        document.Items[0].GitHub.IssueNumber.Should().BeNull();
    }
}
