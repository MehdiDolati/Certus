using Certus.Domain.Research.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Infrastructure.Persistence.Configurations;

public sealed class FormulationEvidenceConfiguration : IEntityTypeConfiguration<FormulationEvidence>
{
    public void Configure(EntityTypeBuilder<FormulationEvidence> builder)
    {
        builder.ToTable("ResearchFormulationEvidence");
        builder.HasKey(evidence => evidence.Id);
        builder.Property(evidence => evidence.Claim).IsRequired();
        builder.Property(evidence => evidence.Provenance).HasConversion<string>().IsRequired();
    }
}
