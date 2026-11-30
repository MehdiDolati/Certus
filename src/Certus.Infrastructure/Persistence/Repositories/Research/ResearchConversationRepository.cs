using System.Data.Common;
using Certus.Application.Research.Exceptions;
using Certus.Domain.Research.Aggregates;
using Certus.Domain.Research.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Certus.Infrastructure.Persistence.Repositories.Research;

public sealed class ResearchConversationRepository : IResearchConversationRepository
{
    private readonly CertusDbContext _db;

    public ResearchConversationRepository(CertusDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<ResearchConversation>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await IncludeConversationDetails(_db.ResearchConversations.AsNoTracking())
                .OrderByDescending(conversation => conversation.UpdatedAt)
                .ToListAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is DbUpdateException or DbException)
        {
            throw new ResearchConversationPersistenceException(
                "Could not retrieve research conversations.",
                exception);
        }
    }

    public async Task<ResearchConversation?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await IncludeConversationDetails(_db.ResearchConversations)
                .SingleOrDefaultAsync(conversation => conversation.Id == id, cancellationToken);
        }
        catch (Exception exception) when (exception is DbUpdateException or DbException)
        {
            throw new ResearchConversationPersistenceException(
                "Could not retrieve the research conversation.",
                exception);
        }
    }

    public async Task AddAsync(
        ResearchConversation conversation,
        CancellationToken cancellationToken = default)
    {
        await _db.ResearchConversations.AddAsync(conversation, cancellationToken);
    }

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is DbUpdateException or DbException)
        {
            throw new ResearchConversationPersistenceException(
                "Could not save the research conversation.",
                exception);
        }
    }

    private static IQueryable<ResearchConversation> IncludeConversationDetails(
        IQueryable<ResearchConversation> conversations) =>
        conversations
            .Include(conversation => conversation.Messages)
            .ThenInclude(message => message.Proposals)
            .Include(conversation => conversation.SharedContextReferences);
}
