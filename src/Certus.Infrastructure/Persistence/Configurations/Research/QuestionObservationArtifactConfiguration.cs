using Certus.Domain.Research.Aggregates;
using Certus.Domain.Research.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Infrastructure.Persistence.Configurations;

public sealed class QuestionObservationArtifactConfiguration : IEntityTypeConfiguration<QuestionObservationArtifact>
{
    public void Configure(EntityTypeBuilder<QuestionObservationArtifact> builder)
    {
        builder.ToTable("QuestionObservationArtifacts");
        builder.HasKey(artifact => artifact.Id);
        builder.Property(artifact => artifact.ArtifactName).IsRequired();
        builder.Property(artifact => artifact.StorageLocation).HasMaxLength(200).IsRequired();
        builder.Property(artifact => artifact.ApprovedAt)
            .HasConversion(value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc))
            .IsRequired();
        builder.Property(artifact => artifact.RawInput).IsRequired();
        builder.Property(artifact => artifact.CoreObservationQuestion).IsRequired();
        builder.Property(artifact => artifact.Context).IsRequired();
        builder.Property(artifact => artifact.AssumptionsInterpretations).IsRequired();
        builder.Property(artifact => artifact.Unknowns).IsRequired();
        builder.Property(artifact => artifact.PrimaryResearchQuestion).IsRequired();
        builder.Property(artifact => artifact.Scope).IsRequired();
        builder.Property(artifact => artifact.OpenClarifications).IsRequired();
        builder.Ignore(artifact => artifact.DomainEvents);

        builder.HasOne<ResearchConversation>()
            .WithMany()
            .HasForeignKey(artifact => artifact.SourceConversationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ResearchQuestion>()
            .WithMany()
            .HasForeignKey(artifact => artifact.SourceQuestionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(artifact => new { artifact.SourceConversationId, artifact.ProposalId }).IsUnique();

        builder.HasMany(artifact => artifact.EvidenceItems)
            .WithOne()
            .HasForeignKey(evidence => evidence.ArtifactId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(artifact => artifact.EvidenceItems)
            .HasField("_evidenceItems")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(artifact => artifact.RelatedQuestions)
            .WithOne()
            .HasForeignKey(question => question.ArtifactId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(artifact => artifact.RelatedQuestions)
            .HasField("_relatedQuestions")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
