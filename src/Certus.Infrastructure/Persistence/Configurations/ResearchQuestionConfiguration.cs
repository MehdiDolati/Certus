using Certus.Domain.Research.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Infrastructure.Persistence.Configurations;

public sealed class ResearchQuestionConfiguration : IEntityTypeConfiguration<ResearchQuestion>
{
    public void Configure(EntityTypeBuilder<ResearchQuestion> builder)
    {
        builder.HasKey(question => question.Id);
        builder.Property(question => question.QuestionText)
            .IsRequired();
        builder.Property(question => question.CreatedAt)
            .HasConversion(
                createdAt => createdAt,
                storedAt => DateTime.SpecifyKind(storedAt, DateTimeKind.Utc))
            .IsRequired();
        builder.Ignore(question => question.DomainEvents);
    }
}
