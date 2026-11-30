using Certus.Domain.Research.Aggregates;
using Certus.Domain.Research.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Infrastructure.Persistence.Configurations;

public sealed class ResearchConversationConfiguration : IEntityTypeConfiguration<ResearchConversation>
{
    public void Configure(EntityTypeBuilder<ResearchConversation> builder)
    {
        builder.ToTable("ResearchConversations");
        builder.HasKey(conversation => conversation.Id);
        builder.Property(conversation => conversation.Status).HasConversion<string>().IsRequired();
        builder.Property(conversation => conversation.Outcome).HasConversion<string>();
        builder.Property(conversation => conversation.OutcomeRationale);
        builder.Property(conversation => conversation.InitialRawInput);
        builder.Property(conversation => conversation.CreatedAt)
            .HasConversion(value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc))
            .IsRequired();
        builder.Property(conversation => conversation.UpdatedAt)
            .HasConversion(value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc))
            .IsRequired();
        builder.Ignore(conversation => conversation.DomainEvents);

        builder.HasOne<ResearchQuestion>()
            .WithMany()
            .HasForeignKey(conversation => conversation.SourceQuestionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(conversation => conversation.Messages)
            .WithOne()
            .HasForeignKey(message => message.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(conversation => conversation.Messages)
            .HasField("_messages")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(conversation => conversation.SharedContextReferences)
            .WithOne()
            .HasForeignKey(reference => reference.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(conversation => conversation.SharedContextReferences)
            .HasField("_sharedContextReferences")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
