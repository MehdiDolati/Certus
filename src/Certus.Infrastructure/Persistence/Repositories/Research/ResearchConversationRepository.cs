using System.Data.Common;
using System.Globalization;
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
        catch (DbUpdateConcurrencyException exception)
        {
            var entries = DescribeConcurrencyEntries(exception);
            throw new ResearchConversationPersistenceException(
                $"Could not save the research conversation because EF Core reported an unexpected affected-row count. Failed entries: {entries}",
                exception);
        }
        catch (Exception exception) when (exception is DbUpdateException or DbException)
        {
            throw new ResearchConversationPersistenceException(
                "Could not save the research conversation.",
                exception);
        }
    }

    private static string DescribeConcurrencyEntries(DbUpdateConcurrencyException exception)
    {
        var descriptions = exception.Entries
            .Select(entry =>
            {
                var key = entry.Metadata.FindPrimaryKey();
                var keyValues = key is null
                    ? "key unavailable"
                    : string.Join(", ", key.Properties.Select(property =>
                    {
                        var value = entry.Property(property.Name).CurrentValue;
                        var displayValue = value is null
                            ? "<null>"
                            : Convert.ToString(value, CultureInfo.InvariantCulture);
                        return $"{property.Name}={displayValue}";
                    }));

                return $"{entry.Metadata.ClrType.Name} ({keyValues}; state: {entry.State})";
            })
            .ToArray();

        return descriptions.Length == 0
            ? "No entity entries were reported."
            : string.Join("; ", descriptions);
    }

    private static IQueryable<ResearchConversation> IncludeConversationDetails(
        IQueryable<ResearchConversation> conversations) =>
        conversations
            .Include(conversation => conversation.Messages)
            .ThenInclude(message => message.Proposals)
            .Include(conversation => conversation.SharedContextReferences);
}
