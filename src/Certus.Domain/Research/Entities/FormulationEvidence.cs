using Certus.Domain.Research.Enums;
using Certus.Domain.SharedKernel;

namespace Certus.Domain.Research.Entities;

public sealed class FormulationEvidence : Entity
{
    public Guid ArtifactId { get; private set; }
    public string Claim { get; private set; } = string.Empty;
    public EvidenceProvenance Provenance { get; private set; }
    public string? SourceReference { get; private set; }

    private FormulationEvidence() { }

    internal FormulationEvidence(
        Guid artifactId,
        string claim,
        EvidenceProvenance provenance,
        string? sourceReference)
        : base(Guid.NewGuid())
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(claim);
        if (!Enum.IsDefined(provenance))
        {
            throw new ArgumentOutOfRangeException(nameof(provenance));
        }

        if (provenance == EvidenceProvenance.Traceable && string.IsNullOrWhiteSpace(sourceReference))
        {
            throw new ArgumentException("Traceable evidence must name its source.", nameof(sourceReference));
        }

        ArtifactId = artifactId;
        Claim = claim;
        Provenance = provenance;
        SourceReference = sourceReference;
    }
}
