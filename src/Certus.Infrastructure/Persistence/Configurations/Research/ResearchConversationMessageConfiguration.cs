using Certus.Domain.Research.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Infrastructure.Persistence.Configurations;

public sealed class ResearchConversationMessageConfiguration : IEntityTypeConfiguration<ResearchConversationMessage>
{
    public void Configure(EntityTypeBuilder<ResearchConversationMessage> builder)
    {
        builder.ToTable("ResearchConversationMessages");
        builder.HasKey(message => message.Id);
        builder.Property(message => message.Id).ValueGeneratedNever();
        builder.Property(message => message.Role).HasConversion<string>().IsRequired();
        builder.Property(message => message.Content).IsRequired();
        builder.Property(message => message.CreatedAt)
            .HasConversion(value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc))
            .IsRequired();
        builder.HasIndex(message => new { message.ConversationId, message.Sequence }).IsUnique();
        builder.HasMany(message => message.Proposals)
            .WithOne()
            .HasForeignKey(proposal => proposal.MessageId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(message => message.Proposals)
            .HasField("_proposals")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
