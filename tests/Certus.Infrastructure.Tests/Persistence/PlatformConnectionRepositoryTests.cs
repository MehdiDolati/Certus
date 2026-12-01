using Certus.Domain.Platform.Aggregates;
using Certus.Domain.Platform.Enums;
using Certus.Domain.Platform.Repositories;
using Certus.Domain.Platform.ValueObjects;
using Certus.Infrastructure.Persistence;
using Certus.Infrastructure.Persistence.Repositories.Platform;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Certus.Infrastructure.Tests.Persistence;

public class PlatformConnectionRepositoryTests : IDisposable
{
    private readonly CertusDbContext _db;
    private readonly IPlatformConnectionRepository _repository;

    public PlatformConnectionRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<CertusDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new CertusDbContext(options);
        _repository = new PlatformConnectionRepository(_db);
    }

    [Fact]
    public async Task PlatformConnectionRepository_QueriesAndUpdate_Should_FilterByPlatformAndPath()
    {
        var matching = CreateConnection("metatrader4", @"C:\MT4\Data\portfolio.json");
        var samePlatformDifferentPath = CreateConnection("metatrader4", @"C:\MT4\Other\portfolio.json");
        var otherPlatform = CreateConnection("other-platform", @"C:\Other\data.json");
        await _repository.AddAsync(matching);
        await _repository.AddAsync(samePlatformDifferentPath);
        await _repository.AddAsync(otherPlatform);

        (await _repository.GetByIdAsync(matching.Id))!.Id.Should().Be(matching.Id);
        (await _repository.GetByIdAsync(Guid.NewGuid())).Should().BeNull();
        (await _repository.GetAllAsync()).Should().HaveCount(3);
        (await _repository.GetByPlatformAsync("metatrader4"))
            .Select(connection => connection.Id)
            .Should().BeEquivalentTo(new[] { matching.Id, samePlatformDifferentPath.Id });
        (await _repository.GetByPlatformAndPathAsync("metatrader4", matching.Config.FilePath!))
            .Select(connection => connection.Id)
            .Should().ContainSingle().Which.Should().Be(matching.Id);

        _db.ChangeTracker.Clear();
        var loaded = await _repository.GetByIdAsync(matching.Id);
        var deploymentId = Guid.NewGuid();
        loaded!.LinkDeployment(deploymentId);
        _repository.Update(loaded);
        await _db.SaveChangesAsync();

        (await _repository.GetByIdAsync(matching.Id))!.PortfolioDeploymentId.Should().Be(deploymentId);
    }

    private static PlatformConnection CreateConnection(string platformId, string filePath) =>
        PlatformConnection.Create(
            platformId,
            "Test platform",
            new PlatformConfig
            {
                PlatformType = PlatformType.MetaTrader4,
                DataFormat = DataFormat.Json,
                FilePath = filePath
            });

    public void Dispose() => _db.Dispose();
}
