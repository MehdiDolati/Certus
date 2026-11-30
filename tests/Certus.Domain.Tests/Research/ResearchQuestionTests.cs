using System.Reflection;
using Certus.Domain.Research.Aggregates;
using FluentAssertions;

namespace Certus.Domain.Tests.Research;

public class ResearchQuestionTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \t\r\n")]
    public void ResearchQuestion_EmptyOrWhitespaceText_Should_Throw(string? text)
    {
        var act = () => new ResearchQuestion(text!);

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("  What drives EUR/USD?  ")]
    [InlineData("\nWhat moves the market?\n")]
    [InlineData("چرا نرخ ارز تغییر می‌کند؟")]
    public void ResearchQuestion_ValidText_Should_PreserveExactText(string text)
    {
        var question = new ResearchQuestion(text);

        question.QuestionText.Should().Be(text);
    }

    [Fact]
    public void ResearchQuestion_Creation_Should_AssignUniqueIdentityAndUtcTimestamp()
    {
        var first = new ResearchQuestion("Same question");
        var second = new ResearchQuestion("Same question");

        first.Id.Should().NotBeEmpty();
        second.Id.Should().NotBe(first.Id);
        first.CreatedAt.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public void ResearchQuestion_EfMaterialization_Should_UseParameterlessConstructor()
    {
        var constructor = typeof(ResearchQuestion).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            Type.EmptyTypes,
            modifiers: null);

        constructor.Should().NotBeNull();
        var question = constructor!.Invoke(null) as ResearchQuestion;

        question.Should().NotBeNull();
        question!.QuestionText.Should().BeEmpty();
    }
}
