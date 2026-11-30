using System.Reflection;
using Certus.Domain.RiskAndPortfolio.Aggregates;
using FluentAssertions;
using NetArchTest.Rules;

namespace Certus.ArchitectureTests;

public class DependencyRuleTests
{
    private static readonly Assembly DomainAssembly = typeof(Portfolio).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(Certus.Application.Portfolios.IPortfolioService).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(Certus.Infrastructure.Persistence.CertusDbContext).Assembly;

    [Fact]
    public void Domain_Should_Not_Reference_Application()
    {
        var result = Types.InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOn("Certus.Application")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"Domain should not reference Application. Violations: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void Domain_Should_Not_Reference_Infrastructure()
    {
        var result = Types.InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOn("Certus.Infrastructure")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"Domain should not reference Infrastructure. Violations: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void Application_Should_Not_Reference_Infrastructure()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .ShouldNot()
            .HaveDependencyOn("Certus.Infrastructure")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"Application should not reference Infrastructure. Violations: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void Domain_Should_Not_Depend_On_EntityFramework()
    {
        var result = Types.InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOn("Microsoft.EntityFrameworkCore")
            .GetResult();

        result.IsSuccessful.Should().BeTrue("Domain should not depend on Entity Framework");
    }

    [Fact]
    public void Application_Should_Not_Depend_On_EntityFramework()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .ShouldNot()
            .HaveDependencyOn("Microsoft.EntityFrameworkCore")
            .GetResult();

        result.IsSuccessful.Should().BeTrue("Application should not depend on Entity Framework");
    }

    [Fact]
    public void Infrastructure_Should_Implement_Domain_Interfaces()
    {
        var result = Types.InAssembly(InfrastructureAssembly)
            .That()
            .DoNotHaveNameMatching("<>*") // Exclude compiler-generated anonymous types
            .And().DoNotHaveNameEndingWith("Data") // Exclude internal serialization DTOs
            .And().DoNotHaveNameEndingWith("Info") // Exclude internal serialization DTOs
            .And().DoNotHaveNameEndingWith("Position") // Exclude internal DTOs
            .And().DoNotHaveNameEndingWith("Stats") // Exclude internal DTOs
            .And().DoNotHaveNameEndingWith("Factory") // Exclude design-time factories
            .And().DoNotHaveNameEndingWith("Snapshot") // Exclude EF Core migration snapshots
            .And().DoNotHaveNameMatching("LocalResearchContentStore|ResearchIntakeOptions|IResearchAddressResolver|IResearchUrlTransport|ResearchFetchedContent|ResearchUrlFetcher|DnsResearchAddressResolver|ResearchUrlTransport|UnavailableQuestionFormulationAgent")
            .And().DoNotResideInNamespaceStartingWith("Coverlet.Core") // Exclude coverage instrumentation
            .And().DoNotResideInNamespaceStartingWith("Certus.Infrastructure.Migrations") // Exclude EF Core migrations
            .And().DoNotHaveName("DatabaseInitializer") // Exclude database startup utility
            .Should()
            .HaveDependencyOn("Certus.Domain")
           .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"Infrastructure should reference Domain. Types without dependency: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void ResearchDomain_Should_NotDependOnOtherBoundedContexts()
    {
        var boundedContexts = new[]
        {
            "Certus.Domain.Evaluation",
            "Certus.Domain.Execution",
            "Certus.Domain.Market",
            "Certus.Domain.Platform",
            "Certus.Domain.RiskAndPortfolio",
            "Certus.Domain.Strategy",
            "Certus.Domain.Coordination"
        };

        foreach (var boundedContext in boundedContexts)
        {
            var result = Types.InAssembly(DomainAssembly)
                .That()
                .ResideInNamespaceStartingWith("Certus.Domain.Research")
                .ShouldNot()
                .HaveDependencyOn(boundedContext)
                .GetResult();

            result.IsSuccessful.Should().BeTrue(
                $"Research should not depend on {boundedContext}. Violations: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    [Fact]
    public void OtherBoundedContexts_Should_Not_Depend_On_Research()
    {
        var boundedContexts = new[]
        {
            "Certus.Domain.Evaluation",
            "Certus.Domain.Execution",
            "Certus.Domain.Market",
            "Certus.Domain.Platform",
            "Certus.Domain.RiskAndPortfolio",
            "Certus.Domain.Strategy",
            "Certus.Domain.Coordination"
        };

        foreach (var boundedContext in boundedContexts)
        {
            var result = Types.InAssembly(DomainAssembly)
                .That()
                .ResideInNamespaceStartingWith(boundedContext)
                .ShouldNot()
                .HaveDependencyOn("Certus.Domain.Research")
                .GetResult();

            result.IsSuccessful.Should().BeTrue(
                $"{boundedContext} should not depend on Research. Violations: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    [Fact]
    public void SharedKernel_Should_NotDependOnResearch()
    {
        var result = Types.InAssembly(DomainAssembly)
            .That()
            .ResideInNamespaceStartingWith("Certus.Domain.SharedKernel")
            .ShouldNot()
            .HaveDependencyOn("Certus.Domain.Research")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"SharedKernel should not depend on Research. Violations: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void ResearchDomain_FeatureAggregates_Should_ExistInResearchContext()
    {
        var researchConversation = DomainAssembly.GetType(
            "Certus.Domain.Research.Aggregates.ResearchConversation");
        var questionObservationArtifact = DomainAssembly.GetType(
            "Certus.Domain.Research.Aggregates.QuestionObservationArtifact");

        researchConversation.Should().NotBeNull();
        questionObservationArtifact.Should().NotBeNull();
    }
}
