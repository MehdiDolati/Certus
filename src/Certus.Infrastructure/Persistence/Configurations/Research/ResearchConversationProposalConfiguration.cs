using System.Text.Json;
using Certus.Domain.Research.Aggregates;
using Certus.Domain.Research.Entities;
using Certus.Domain.Research.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Infrastructure.Persistence.Configurations;

public sealed class ResearchConversationProposalConfiguration : IEntityTypeConfiguration<ResearchConversationProposal>
{
    public void Configure(EntityTypeBuilder<ResearchConversationProposal> builder)
    {
        builder.ToTable("ResearchConversationProposals");
        builder.HasKey(proposal => new { proposal.ConversationId, proposal.ProposalId });
        builder.Property(proposal => proposal.ProposalId).ValueGeneratedNever();
        builder.Property(proposal => proposal.Readiness).HasConversion<string>().IsRequired();
        builder.Property(proposal => proposal.BlockingClarification);
        builder.Property(proposal => proposal.ReviewStatus).HasConversion<string>().IsRequired();
        builder.Property(proposal => proposal.ApprovedArtifactId);
        builder.Property(proposal => proposal.Payload)
            .HasConversion(
                payload => JsonSerializer.Serialize(payload, (JsonSerializerOptions?)null),
                json => JsonSerializer.Deserialize<QuestionObservationContent>(json, (JsonSerializerOptions?)null)!);
        builder.HasOne<ResearchConversation>()
            .WithMany()
            .HasForeignKey(proposal => proposal.ConversationId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<QuestionObservationArtifact>()
            .WithMany()
            .HasForeignKey(proposal => proposal.ApprovedArtifactId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
