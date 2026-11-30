using Certus.Domain.Research.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Infrastructure.Persistence.Configurations;

public sealed class RelatedResearchQuestionConfiguration : IEntityTypeConfiguration<RelatedResearchQuestion>
{
    public void Configure(EntityTypeBuilder<RelatedResearchQuestion> builder)
    {
        builder.ToTable("ResearchRelatedQuestions");
        builder.HasKey(question => question.Id);
        builder.Property(question => question.QuestionText).IsRequired();
    }
}
