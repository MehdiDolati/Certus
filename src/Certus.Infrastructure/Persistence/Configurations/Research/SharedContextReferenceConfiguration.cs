using Certus.Domain.Research.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Certus.Infrastructure.Persistence.Configurations;

public sealed class SharedContextReferenceConfiguration : IEntityTypeConfiguration<SharedContextReference>
{
    public void Configure(EntityTypeBuilder<SharedContextReference> builder)
    {
        builder.ToTable("ResearchSharedContextReferences");
        builder.HasKey(reference => reference.Id);
        builder.Property(reference => reference.Kind).HasConversion<string>().IsRequired();
        builder.Property(reference => reference.DisplayName).IsRequired();
        builder.Property(reference => reference.MediaType).IsRequired();
        builder.Property(reference => reference.ContentHash).IsRequired();
        builder.Property(reference => reference.ExtractionStatus).HasConversion<string>().IsRequired();
        builder.Property(reference => reference.CreatedAt)
            .HasConversion(value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc))
            .IsRequired();
        builder.HasIndex(reference => new { reference.ConversationId, reference.CreatedAt });
    }
}
