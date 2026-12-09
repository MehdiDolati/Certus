using Certus.Domain.Evaluation.Entities;
using Certus.Domain.RiskAndPortfolio.Aggregates;
using Certus.Domain.RiskAndPortfolio.Enums;
using Certus.Domain.SharedKernel;
using Certus.Domain.Strategy.Aggregates;
using Certus.Domain.Strategy.Enums;
using Certus.Domain.Strategy.ValueObjects;
using Certus.Infrastructure.Persistence;
using Certus.Infrastructure.Persistence.Repositories;
using Certus.Infrastructure.Persistence.Repositories.Evaluation;
using Certus.Infrastructure.Persistence.Repositories.Strategy;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Certus.Infrastructure.Tests.Persistence;

public class TradingRepositoryTests : IAsyncLifetime
{
    private static readonly DateTime From = new(2026, 7, 2, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime To = new(2026, 7, 4, 6, 0, 0, DateTimeKind.Utc);

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private CertusDbContext _db = null!;
    private PortfolioRepository _portfolios = null!;
    private StrategyDefinitionRepository _strategies = null!;
    private PerformanceSnapshotRepository _snapshots = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<CertusDbContext>().UseSqlite(_connection).Options;
        _db = new CertusDbContext(options);
        await _db.Database.EnsureCreatedAsync();
        _portfolios = new PortfolioRepository(_db);
        _strategies = new StrategyDefinitionRepository(_db);
        _snapshots = new PerformanceSnapshotRepository(_db);
    }

    [Fact]
    public async Task PortfolioRepository_GetAllAndGetByStatusAsync_Should_ReturnOnlyMatchingStatuses()
    {
        var active = CreatePortfolio("Active portfolio");
        var paused = CreatePortfolio("Paused portfolio");
        paused.Pause();
        await _portfolios.AddAsync(active);
        await _portfolios.AddAsync(paused);
        (await _portfolios.SaveChangesAsync()).Should().BeGreaterThan(0);
        _db.ChangeTracker.Clear();

        (await _portfolios.GetAllAsync()).Select(portfolio => portfolio.Id)
            .Should().BeEquivalentTo([active.Id, paused.Id]);
        (await _portfolios.GetByStatusAsync(PortfolioStatus.Paused))
            .Should().ContainSingle().Which.Id.Should().Be(paused.Id);
        (await _portfolios.GetByStatusAsync(PortfolioStatus.Closed)).Should().BeEmpty();
        (await _portfolios.GetByIdAsync(Guid.NewGuid())).Should().BeNull();
    }

    [Fact]
    public async Task PortfolioRepository_Update_DetachedPortfolio_Should_PersistDetailsAndClosedStatus()
    {
        var portfolio = CreatePortfolio("Original portfolio");
        await _portfolios.AddAsync(portfolio);
        await _portfolios.SaveChangesAsync();
        _db.ChangeTracker.Clear();
        var detached = await _portfolios.GetByIdAsync(portfolio.Id);
        detached.Should().NotBeNull();
        detached!.AllocatedCapital.Should().Be(new Money(12_500.75m, Currency.EUR));
        _db.ChangeTracker.Entries().Should().BeEmpty();

        detached.UpdateDetails("Revised portfolio", "Revised risk targets", 0.23m, 1.4m);
        detached.Close();
        _portfolios.Update(detached);
        (await _portfolios.SaveChangesAsync()).Should().BeGreaterThan(0);
        _db.ChangeTracker.Clear();

        var reloaded = await _portfolios.GetByIdAsync(portfolio.Id);
        reloaded.Should().NotBeNull();
        reloaded!.Name.Should().Be("Revised portfolio");
        reloaded.Description.Should().Be("Revised risk targets");
        reloaded.TargetReturn.Should().Be(0.23m);
        reloaded.TargetSharpe.Should().Be(1.4m);
        reloaded.Status.Should().Be(PortfolioStatus.Closed);
    }

    [Fact]
    public async Task StrategyDefinitionRepository_GetByPortfolioIdAsync_AssignedStrategies_Should_UsePersistedSlots()
    {
        var firstPortfolio = CreatePortfolio("First portfolio");
        var secondPortfolio = CreatePortfolio("Second portfolio");
        var firstOnly = CreateStrategy("First only");
        var shared = CreateStrategy("Shared strategy");
        var secondOnly = CreateStrategy("Second only");
        var unassigned = CreateStrategy("Unassigned strategy");
        firstOnly.AssignToPortfolio(firstPortfolio.Id, new Weight(0.6m));
        shared.AssignToPortfolio(firstPortfolio.Id, new Weight(0.4m));
        shared.AssignToPortfolio(secondPortfolio.Id, new Weight(0.5m));
        secondOnly.AssignToPortfolio(secondPortfolio.Id, new Weight(0.5m));
        await _portfolios.AddAsync(firstPortfolio);
        await _portfolios.AddAsync(secondPortfolio);
        await _strategies.AddAsync(firstOnly);
        await _strategies.AddAsync(shared);
        await _strategies.AddAsync(secondOnly);
        await _strategies.AddAsync(unassigned);
        var unitOfWork = new UnitOfWork(_db);

        (await _strategies.GetByPortfolioIdAsync(firstPortfolio.Id)).Should().BeEmpty();
        (await unitOfWork.SaveChangesAsync()).Should().BeGreaterThan(0);
        _db.ChangeTracker.Clear();

        (await _portfolios.GetByIdAsync(firstPortfolio.Id)).Should().NotBeNull();
        (await _strategies.GetByPortfolioIdAsync(firstPortfolio.Id)).Select(strategy => strategy.Id)
            .Should().BeEquivalentTo([firstOnly.Id, shared.Id]);
        (await _strategies.GetByPortfolioIdAsync(secondPortfolio.Id)).Select(strategy => strategy.Id)
            .Should().BeEquivalentTo([shared.Id, secondOnly.Id]);
        (await _strategies.GetByPortfolioIdAsync(Guid.NewGuid())).Should().BeEmpty();
    }

    [Fact]
    public async Task StrategyDefinitionRepository_GetAllAndGetByStatusAsync_Should_ReturnOnlyMatchingStatuses()
    {
        var active = CreateStrategy("Active strategy");
        active.Activate();
        var draft = CreateStrategy("Draft strategy");
        await _strategies.AddAsync(active);
        await _strategies.AddAsync(draft);
        (await _strategies.SaveChangesAsync()).Should().BeGreaterThan(0);
        _db.ChangeTracker.Clear();

        (await _strategies.GetAllAsync()).Select(strategy => strategy.Id)
            .Should().BeEquivalentTo([active.Id, draft.Id]);
        (await _strategies.GetByStatusAsync(StrategyStatus.Active))
            .Should().ContainSingle().Which.Id.Should().Be(active.Id);
        (await _strategies.GetByStatusAsync(StrategyStatus.Retired)).Should().BeEmpty();
        (await _strategies.GetByIdAsync(Guid.NewGuid())).Should().BeNull();
    }

    [Fact]
    public async Task StrategyDefinitionRepository_Update_DetachedStrategy_Should_PersistDetailsAndRetiredStatus()
    {
        var strategy = CreateStrategy("Original strategy");
        await _strategies.AddAsync(strategy);
        await _strategies.SaveChangesAsync();
        _db.ChangeTracker.Clear();
        var detached = await _strategies.GetByIdAsync(strategy.Id);
        detached.Should().NotBeNull();
        detached!.Type.Should().Be(new StrategyType(StrategyCategory.Momentum, "Breakout"));
        _db.ChangeTracker.Entries().Should().BeEmpty();
        var updatedType = new StrategyType(StrategyCategory.MeanReversion, "Intraday");

        detached.UpdateDetails("Revised strategy", updatedType, 0.21m, "Revised signal");
        detached.Retire();
        _strategies.Update(detached);
        (await _strategies.SaveChangesAsync()).Should().BeGreaterThan(0);
        _db.ChangeTracker.Clear();

        var reloaded = await _strategies.GetByIdAsync(strategy.Id);
        reloaded.Should().NotBeNull();
        reloaded!.Name.Should().Be("Revised strategy");
        reloaded.Type.Should().Be(updatedType);
        reloaded.TargetReturn.Should().Be(0.21m);
        reloaded.Description.Should().Be("Revised signal");
        reloaded.Status.Should().Be(StrategyStatus.Retired);
    }

    [Fact]
    public async Task PerformanceSnapshotRepository_GetByPortfolioIdAsync_OptionalBounds_Should_IncludeWholeBoundaryDates()
    {
        var portfolioId = Guid.NewGuid();
        var strategyId = Guid.NewGuid();
        var before = CreateSnapshot(portfolioId, strategyId, day: 1);
        var lower = CreateSnapshot(portfolioId, strategyId, day: 2);
        var upperRollup = CreateSnapshot(portfolioId, null, day: 4);
        var after = CreateSnapshot(portfolioId, strategyId, day: 5);
        var otherPortfolio = CreateSnapshot(Guid.NewGuid(), strategyId, day: 3);
        await PersistSnapshotsAsync(before, lower, upperRollup, after, otherPortfolio);

        var bounded = await _snapshots.GetByPortfolioIdAsync(portfolioId, From, To);

        bounded.Select(snapshot => snapshot.Id).Should().BeEquivalentTo([lower.Id, upperRollup.Id]);
        bounded.Single(snapshot => snapshot.Id == upperRollup.Id).StrategyId.Should().BeNull();
        (await _snapshots.GetByPortfolioIdAsync(portfolioId, From, null)).Select(snapshot => snapshot.Id)
            .Should().BeEquivalentTo([lower.Id, upperRollup.Id, after.Id]);
        (await _snapshots.GetByPortfolioIdAsync(portfolioId, null, To)).Select(snapshot => snapshot.Id)
            .Should().BeEquivalentTo([before.Id, lower.Id, upperRollup.Id]);
        (await _snapshots.GetByPortfolioIdAsync(portfolioId, null, null)).Select(snapshot => snapshot.Id)
            .Should().BeEquivalentTo([before.Id, lower.Id, upperRollup.Id, after.Id]);
    }

    [Fact]
    public async Task PerformanceSnapshotRepository_GetByStrategyIdAsync_OptionalBounds_Should_ExcludeOtherStrategiesAndRollups()
    {
        var portfolioId = Guid.NewGuid();
        var strategyId = Guid.NewGuid();
        var before = CreateSnapshot(portfolioId, strategyId, day: 1);
        var lower = CreateSnapshot(portfolioId, strategyId, day: 2);
        var upper = CreateSnapshot(portfolioId, strategyId, day: 4);
        var after = CreateSnapshot(portfolioId, strategyId, day: 5);
        var rollup = CreateSnapshot(portfolioId, null, day: 3);
        var otherStrategy = CreateSnapshot(portfolioId, Guid.NewGuid(), day: 3);
        await PersistSnapshotsAsync(before, lower, upper, after, rollup, otherStrategy);

        var bounded = await _snapshots.GetByStrategyIdAsync(strategyId, From, To);

        bounded.Select(snapshot => snapshot.Id).Should().BeEquivalentTo([lower.Id, upper.Id]);
        bounded.Single(snapshot => snapshot.Id == lower.Id).DailyPnL.Should().Be(25.75m);
        (await _snapshots.GetByStrategyIdAsync(strategyId, From, null)).Select(snapshot => snapshot.Id)
            .Should().BeEquivalentTo([lower.Id, upper.Id, after.Id]);
        (await _snapshots.GetByStrategyIdAsync(strategyId, null, To)).Select(snapshot => snapshot.Id)
            .Should().BeEquivalentTo([before.Id, lower.Id, upper.Id]);
        (await _snapshots.GetByStrategyIdAsync(strategyId, null, null)).Select(snapshot => snapshot.Id)
            .Should().BeEquivalentTo([before.Id, lower.Id, upper.Id, after.Id]);
    }

    private static Portfolio CreatePortfolio(string name) =>
        new(Guid.NewGuid(), name, 0.15m, 1.2m, new Money(12_500.75m, Currency.EUR));

    private static StrategyDefinition CreateStrategy(string name) =>
        new(Guid.NewGuid(), name, new StrategyType(StrategyCategory.Momentum, "Breakout"), 0.15m);

    private static PerformanceSnapshot CreateSnapshot(Guid portfolioId, Guid? strategyId, int day) =>
        new(Guid.NewGuid(), Guid.NewGuid(), portfolioId, strategyId, new DateOnly(2026, 7, day),
            actualReturn: 0.02m, supposedReturn: 0.01m, dailyPnL: 25.75m, equity: 10_000m,
            drawdown: 0.03m, sharpe: 1.2m);

    private async Task PersistSnapshotsAsync(PerformanceSnapshot first, params PerformanceSnapshot[] remaining)
    {
        await _snapshots.AddAsync(first);
        await _snapshots.AddRangeAsync(remaining);
        (await _snapshots.SaveChangesAsync()).Should().Be(1 + remaining.Length);
        _db.ChangeTracker.Clear();
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
