using Certus.Domain.Platform.Events;
using Certus.Domain.SharedKernel;
using FluentAssertions;

namespace Certus.Domain.Tests.Platform;

public class PlatformEventTests
{
    [Fact]
    public void DataReceived_Should_Implement_IDomainEvent()
    {
        var @event = new DataReceived
        {
            ConnectionId = Guid.NewGuid(),
            DataType = "portfolio_status",
            RecordCount = 5
        };

        @event.Should().BeAssignableTo<IDomainEvent>();
        @event.EventId.Should().NotBeEmpty();
        @event.OccurredOn.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
        @event.ConnectionId.Should().NotBeEmpty();
        @event.DataType.Should().Be("portfolio_status");
        @event.RecordCount.Should().Be(5);
    }

    [Fact]
    public void StrategyStatusChanged_Should_Implement_IDomainEvent()
    {
        var @event = new StrategyStatusChanged
        {
            StrategyId = Guid.NewGuid(),
            ExternalId = "EA_01",
            IsNowActive = true,
            WasActive = false
        };

        @event.Should().BeAssignableTo<IDomainEvent>();
        @event.EventId.Should().NotBeEmpty();
        @event.StrategyId.Should().NotBeEmpty();
        @event.ExternalId.Should().Be("EA_01");
        @event.IsNowActive.Should().BeTrue();
        @event.WasActive.Should().BeFalse();
    }

    [Fact]
    public void StrategyStatusChanged_Equality_Should_Be_By_All_Fields()
    {
        var id = Guid.NewGuid();
        var eventId = Guid.NewGuid();
        var occurredOn = DateTime.UtcNow;

        var left = new StrategyStatusChanged
        {
            EventId = eventId,
            OccurredOn = occurredOn,
            StrategyId = id,
            ExternalId = "EA_01",
            IsNowActive = true,
            WasActive = false
        };

        var right = new StrategyStatusChanged
        {
            EventId = eventId,
            OccurredOn = occurredOn,
            StrategyId = id,
            ExternalId = "EA_01",
            IsNowActive = true,
            WasActive = false
        };

        left.Should().Be(right);
    }

    [Fact]
    public void PlatformConnected_Should_Preserve_Connection_Payload()
    {
        var connectionId = Guid.NewGuid();
        var @event = new PlatformConnected
        {
            ConnectionId = connectionId,
            PlatformId = "metatrader4"
        };

        @event.Should().BeAssignableTo<IDomainEvent>();
        @event.EventId.Should().NotBeEmpty();
        @event.OccurredOn.Kind.Should().Be(DateTimeKind.Utc);
        @event.ConnectionId.Should().Be(connectionId);
        @event.PlatformId.Should().Be("metatrader4");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Disconnected by user")]
    public void PlatformDisconnected_Should_Preserve_Connection_And_Optional_Reason(string? reason)
    {
        var connectionId = Guid.NewGuid();
        var @event = new PlatformDisconnected
        {
            ConnectionId = connectionId,
            PlatformId = "metatrader4",
            Reason = reason
        };

        @event.Should().BeAssignableTo<IDomainEvent>();
        @event.EventId.Should().NotBeEmpty();
        @event.OccurredOn.Kind.Should().Be(DateTimeKind.Utc);
        @event.ConnectionId.Should().Be(connectionId);
        @event.PlatformId.Should().Be("metatrader4");
        @event.Reason.Should().Be(reason);
    }

    [Fact]
    public void PlatformConnectionError_Should_Preserve_Connection_And_Error()
    {
        var connectionId = Guid.NewGuid();
        var @event = new PlatformConnectionError
        {
            ConnectionId = connectionId,
            PlatformId = "metatrader4",
            Error = "Portfolio snapshot could not be read"
        };

        @event.Should().BeAssignableTo<IDomainEvent>();
        @event.EventId.Should().NotBeEmpty();
        @event.OccurredOn.Kind.Should().Be(DateTimeKind.Utc);
        @event.ConnectionId.Should().Be(connectionId);
        @event.PlatformId.Should().Be("metatrader4");
        @event.Error.Should().Be("Portfolio snapshot could not be read");
    }

    [Fact]
    public void PortfolioImported_Should_Preserve_Portfolio_And_Connection_Identifiers()
    {
        var portfolioId = Guid.NewGuid();
        var connectionId = Guid.NewGuid();
        var @event = new PortfolioImported
        {
            PortfolioId = portfolioId,
            ConnectionId = connectionId,
            ExternalId = "MT4_12345"
        };

        @event.Should().BeAssignableTo<IDomainEvent>();
        @event.EventId.Should().NotBeEmpty();
        @event.OccurredOn.Kind.Should().Be(DateTimeKind.Utc);
        @event.PortfolioId.Should().Be(portfolioId);
        @event.ConnectionId.Should().Be(connectionId);
        @event.ExternalId.Should().Be("MT4_12345");
    }

    [Fact]
    public void TradeImported_Should_Preserve_Trade_Identifiers_And_PnL()
    {
        var tradeId = Guid.NewGuid();
        var strategyId = Guid.NewGuid();
        var @event = new TradeImported
        {
            TradeId = tradeId,
            StrategyId = strategyId,
            ExternalId = "12345678",
            PnL = -17.25m
        };

        @event.Should().BeAssignableTo<IDomainEvent>();
        @event.EventId.Should().NotBeEmpty();
        @event.OccurredOn.Kind.Should().Be(DateTimeKind.Utc);
        @event.TradeId.Should().Be(tradeId);
        @event.StrategyId.Should().Be(strategyId);
        @event.ExternalId.Should().Be("12345678");
        @event.PnL.Should().Be(-17.25m);
    }
}
