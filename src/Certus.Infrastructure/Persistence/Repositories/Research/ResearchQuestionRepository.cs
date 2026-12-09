using System.Data.Common;
using Certus.Application.Research.Exceptions;
using Certus.Domain.Research.Aggregates;
using Certus.Domain.Research.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Certus.Infrastructure.Persistence.Repositories.Research;

public sealed class ResearchQuestionRepository : IResearchQuestionRepository
{
    private readonly CertusDbContext _db;

    public ResearchQuestionRepository(CertusDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<ResearchQuestion>> GetAllAsync()
    {
        try
        {
            return await _db.ResearchQuestions.AsNoTracking()
                .OrderByDescending(question => question.CreatedAt)
                .ToListAsync();
        }
        catch (Exception exception) when (exception is DbUpdateException or DbException)
        {
            throw new ResearchQuestionPersistenceException("Could not retrieve research questions.", exception);
        }
    }

    public async Task<ResearchQuestion?> GetByIdAsync(Guid id)
    {
        try
        {
            return await _db.ResearchQuestions.AsNoTracking()
                .FirstOrDefaultAsync(question => question.Id == id);
        }
        catch (Exception exception) when (exception is DbUpdateException or DbException)
        {
            throw new ResearchQuestionPersistenceException("Could not retrieve the research question.", exception);
        }
    }

    public async Task AddAsync(ResearchQuestion question)
    {
        await _db.ResearchQuestions.AddAsync(question);
    }

    public async Task<int> SaveChangesAsync()
    {
        try
        {
            return await _db.SaveChangesAsync();
        }
        catch (Exception exception) when (exception is DbUpdateException or DbException)
        {
            // A failed insert must not be carried over into a later manual retry.
            var pendingQuestions = _db.ChangeTracker.Entries<ResearchQuestion>()
                .Where(entry => entry.State == EntityState.Added)
                .ToArray();
            foreach (var entry in pendingQuestions)
                entry.State = EntityState.Detached;

            throw new ResearchQuestionPersistenceException("Could not save the research question.", exception);
        }
    }
}
