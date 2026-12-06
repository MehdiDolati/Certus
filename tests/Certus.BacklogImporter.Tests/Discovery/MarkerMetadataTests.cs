using Certus.BacklogImporter.Discovery;
using Certus.BacklogImporter.Models;
using FluentAssertions;

namespace Certus.BacklogImporter.Tests.Discovery;

public class MarkerMetadataTests
{
    [Fact]
    public void AppendMetadata_MissingBlock_Should_CreateDelimiters()
    {
        var body = "Manual body";

        var updated = ImporterMetadata.Update(body, new ImporterOperationMetadata());

        updated.Should().Contain(ImporterMetadata.StartDelimiter);
        updated.Should().Contain(ImporterMetadata.EndDelimiter);
        updated.Should().Contain("Manual body");
    }

    [Fact]
    public void Parse_DuplicateBlocks_Should_RejectAsConflict()
    {
        var body = $"{ImporterMetadata.StartDelimiter}\nissue_created: pending\n{ImporterMetadata.EndDelimiter}\n" +
                   $"{ImporterMetadata.StartDelimiter}\nissue_created: completed\n{ImporterMetadata.EndDelimiter}";

        var result = ImporterMetadata.TryParse(body);

        result.IsValid.Should().BeFalse();
    }
}
