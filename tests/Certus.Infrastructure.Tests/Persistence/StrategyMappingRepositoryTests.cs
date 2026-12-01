using Certus.Domain.Platform.Entities;
using Certus.Domain.Platform.Repositories;
using Certus.Infrastructure.Persistence;
using Certus.Infrastructure.Persistence.Repositories.Platform;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Certus.Infrastructure.Tests.Persistence;

public class StrategyMappingRepositoryTests : IDisposable
{
    private readonly CertusDbContext _db;
    private readonly IStrategyMappingRepository _repository;

    public StrategyMappingRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<CertusDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new CertusDbContext(options);
        _repository = new StrategyMappingRepository(_db);
    }

    [Fact]
    public async Task StrategyMappingRepository_Queries_Should_FilterAndOrderByCreatedAt()
    {
        var connectionId = Guid.NewGuid();
        var otherConnectionMapping = new StrategyMapping(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "other",
            Guid.NewGuid());
        var olderMapping = new StrategyMapping(
            Guid.NewGuid(),
            connectionId,
            "older",
            Guid.NewGuid());
        await Task.Delay(10);
        var newerMapping = new StrategyMapping(
            Guid.NewGuid(),
            connectionId,
            "newer",
            Guid.NewGuid());

        await _repository.AddAsync(otherConnectionMapping);
        await _repository.AddAsync(olderMapping);
        await _repository.AddAsync(newerMapping);
        await _db.SaveChangesAsync();

        (await _repository.GetByConnectionAndExternalIdAsync(connectionId, "newer"))
            .Should().BeEquivalentTo(newerMapping);
        (await _repository.GetByConnectionAndExternalIdAsync(connectionId, "missing"))
            .Should().BeNull();
        (await _repository.GetByConnectionIdAsync(connectionId))
            .Select(mapping => mapping.Id)
            .Should().ContainInOrder(newerMapping.Id, olderMapping.Id);
    }

    public void Dispose() => _db.Dispose();
}
