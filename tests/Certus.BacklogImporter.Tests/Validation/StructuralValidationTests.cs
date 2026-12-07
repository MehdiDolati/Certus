using Certus.BacklogImporter.Models;
using Certus.BacklogImporter.Validation;
using FluentAssertions;

namespace Certus.BacklogImporter.Tests.Validation;

public class StructuralValidationTests
{
    [Theory]
    [InlineData("Task")]
    [InlineData("Bug")]
    public void ValidateItem_UnsupportedType_Should_Fail(string type)
    {
        var item = new BacklogItem
        {
            Id = "E1",
            Type = type == "Task" ? BacklogItemType.Unknown : BacklogItemType.Unknown,
            Title = "Title",
            Description = "Description",
            Scope = "mandatory-release-1",
            Status = "Backlog"
        };
        var document = new BacklogDocument { SchemaVersion = 1, Product = "Certus", Items = [item] };

        var errors = BacklogValidator.ValidateItem(document, item);

        errors.Should().Contain(error => error.Contains("type"));
    }

    [Fact]
    public void ValidateItem_DependencyCycle_Should_Fail()
    {
        var epic = new BacklogItem
        {
            Id = "E1",
            Type = BacklogItemType.Epic,
            Title = "A",
            Description = "A",
            Scope = "mandatory-release-1",
            Status = "Backlog",
            Dependencies = ["E2"]
        };
        var feature = new BacklogItem
        {
            Id = "E2",
            Type = BacklogItemType.Feature,
            Title = "B",
            Description = "B",
            Scope = "later-release",
            Status = "Done",
            Dependencies = ["E1"]
        };
        var document = new BacklogDocument { SchemaVersion = 1, Product = "Certus", Items = [epic, feature] };

        BacklogValidator.ValidateItem(document, epic).Should().Contain(error => error.Contains("cycle"));
    }

    [Theory]
    [InlineData("other")]
    [InlineData("Waiting")]
    public void ValidateItem_UnsupportedScopeOrStatus_Should_Fail(string unsupported)
    {
        var item = new BacklogItem
        {
            Id = "E1",
            Type = BacklogItemType.Epic,
            Title = "Title",
            Description = "Description",
            Scope = unsupported == "other" ? unsupported : "mandatory-release-1",
            Status = unsupported == "Waiting" ? unsupported : "Backlog"
        };
        var document = new BacklogDocument { SchemaVersion = 1, Product = "Certus", Items = [item] };

        BacklogValidator.ValidateItem(document, item).Should().Contain(error =>
            error.Contains("scope") || error.Contains("status"));
    }
}
