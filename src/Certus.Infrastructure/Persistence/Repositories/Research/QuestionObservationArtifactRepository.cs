using System.Data.Common;
using Certus.Application.Research.Exceptions;
using Certus.Domain.Research.Aggregates;
using Certus.Domain.Research.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Certus.Infrastructure.Persistence.Repositories.Research;

public sealed class QuestionObservationArtifactRepository : IQuestionObservationArtifactRepository
{
    private readonly CertusDbContext _db;

    public QuestionObservationArtifactRepository(CertusDbContext db)
    {
        _db = db;
    }

    public async Task<QuestionObservationArtifact?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await IncludeArtifactDetails(_db.QuestionObservationArtifacts.AsNoTracking())
                .SingleOrDefaultAsync(artifact => artifact.Id == id, cancellationToken);
        }
        catch (Exception exception) when (exception is DbUpdateException or DbException)
        {
            throw new QuestionObservationArtifactPersistenceException(
                "Could not retrieve the Question / Observation artifact.",
                exception);
        }
    }

    public async Task<IReadOnlyList<QuestionObservationArtifact>> GetByConversationIdAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await IncludeArtifactDetails(_db.QuestionObservationArtifacts.AsNoTracking())
                .Where(artifact => artifact.SourceConversationId == conversationId)
                .OrderBy(artifact => artifact.ApprovedAt)
                .ToListAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is DbUpdateException or DbException)
        {
            throw new QuestionObservationArtifactPersistenceException(
                "Could not retrieve Question / Observation artifacts for the conversation.",
                exception);
        }
    }

    public async Task AddAsync(
        QuestionObservationArtifact artifact,
        CancellationToken cancellationToken = default)
    {
        await _db.QuestionObservationArtifacts.AddAsync(artifact, cancellationToken);
    }

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is DbUpdateException or DbException)
        {
            throw new QuestionObservationArtifactPersistenceException(
                "Could not save the Question / Observation artifact.",
                exception);
        }
    }

    private static IQueryable<QuestionObservationArtifact> IncludeArtifactDetails(
        IQueryable<QuestionObservationArtifact> artifacts) =>
        artifacts
            .Include(artifact => artifact.EvidenceItems)
            .Include(artifact => artifact.RelatedQuestions);
}
