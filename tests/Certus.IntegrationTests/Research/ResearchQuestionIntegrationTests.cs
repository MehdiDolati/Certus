using Certus.Application.Research;
using Certus.Application.Research.DTOs;
using Certus.IntegrationTests;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Certus.IntegrationTests.Research;

public class ResearchQuestionIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ResearchQuestionIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ResearchQuestionIntegration_FreshScope_Should_PreserveSavedQuestion()
    {
        const string text = "  How do market sessions affect volatility?\nچرا؟  ";
        ResearchQuestionDto saved;
        using (var creationScope = _factory.Services.CreateScope())
        {
            var service = creationScope.ServiceProvider.GetRequiredService<IResearchQuestionService>();
            saved = await service.CreateAsync(text);
        }

        using var retrievalScope = _factory.Services.CreateScope();
        var retrievalService = retrievalScope.ServiceProvider.GetRequiredService<IResearchQuestionService>();
        var loaded = await retrievalService.GetByIdAsync(saved.Id);
        var list = await retrievalService.GetAllAsync();

        loaded.Should().NotBeNull();
        loaded!.QuestionText.Should().Be(text);
        loaded.CreatedAt.Kind.Should().Be(DateTimeKind.Utc);
        list.Should().Contain(question => question.Id == saved.Id);
    }

    [Fact]
    public async Task ResearchQuestionIntegration_HostRestart_Should_PreserveSavedQuestion()
    {
        const string text = "Question survives a Dashboard restart";
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var firstHost = new CustomWebApplicationFactory(connection);
        await firstHost.InitializeAsync();

        ResearchQuestionDto saved;
        using (var creationScope = firstHost.Services.CreateScope())
        {
            var service = creationScope.ServiceProvider.GetRequiredService<IResearchQuestionService>();
            saved = await service.CreateAsync(text);
        }

        await firstHost.DisposeAsync();

        var restartedHost = new CustomWebApplicationFactory(connection);
        await restartedHost.InitializeAsync();
        try
        {
            using var retrievalScope = restartedHost.Services.CreateScope();
            var service = retrievalScope.ServiceProvider.GetRequiredService<IResearchQuestionService>();
            var loaded = await service.GetByIdAsync(saved.Id);

            loaded.Should().NotBeNull();
            loaded!.QuestionText.Should().Be(text);
        }
        finally
        {
            await restartedHost.DisposeAsync();
        }
    }

    [Fact]
    public async Task ResearchQuestionIntegration_DuplicateText_Should_HaveSeparateIdentitiesAndNewestFirst()
    {
        using var creationScope = _factory.Services.CreateScope();
        var creationService = creationScope.ServiceProvider.GetRequiredService<IResearchQuestionService>();
        var older = await creationService.CreateAsync("Duplicate question");
        await Task.Delay(20);
        var newer = await creationService.CreateAsync("Duplicate question");

        using var listScope = _factory.Services.CreateScope();
        var listService = listScope.ServiceProvider.GetRequiredService<IResearchQuestionService>();
        var olderBefore = await listService.GetByIdAsync(older.Id);
        var newerBefore = await listService.GetByIdAsync(newer.Id);
        var result = await listService.GetAllAsync();

        newer.Id.Should().NotBe(older.Id);
        newer.CreatedAt.Should().BeAfter(older.CreatedAt);
        result.Select(question => question.Id).Should().ContainInOrder(newer.Id, older.Id);

        using var verificationScope = _factory.Services.CreateScope();
        var verificationService = verificationScope.ServiceProvider.GetRequiredService<IResearchQuestionService>();
        olderBefore.Should().Be(older);
        newerBefore.Should().Be(newer);
        (await verificationService.GetByIdAsync(older.Id)).Should().Be(olderBefore);
        (await verificationService.GetByIdAsync(newer.Id)).Should().Be(newerBefore);
    }
}
