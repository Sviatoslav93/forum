using Forum.Moderation.Api.Domain.Reports;
using FunctionalPrimitives.Errors;

namespace Forum.Moderation.Api.Tests.Domain;

public sealed class ReasonTests
{
    [Theory]
    [InlineData("Spam", ReasonCategory.Spam)]
    [InlineData("harassment", ReasonCategory.Harassment)]
    [InlineData("HATESPEECH", ReasonCategory.HateSpeech)]
    [InlineData("Other", ReasonCategory.Other)]
    public void Create_KnownCategory_IgnoresCase(string category, ReasonCategory expected)
    {
        var reason = Reason.Create(category, "Selling pills in every thread.");

        reason.IsSuccess.ShouldBeTrue();
        reason.Value.Category.ShouldBe(expected);
        reason.Value.Text.ShouldBe("Selling pills in every thread.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Rude")]
    [InlineData("2")] // A number would parse as an enum value; only names are categories.
    public void Create_UnknownCategory_FailsWithValidation(string? category)
    {
        var reason = Reason.Create(category, "Some text");

        reason.Errors.ShouldHaveSingleItem().ShouldBeOfType<ValidationError>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_NoText_FailsWithValidation(string? text)
    {
        var reason = Reason.Create("Spam", text);

        reason.Errors.ShouldHaveSingleItem().ShouldBeOfType<ValidationError>();
    }

    [Fact]
    public void Create_TextAtMaxLength_Succeeds() =>
        Reason.Create("Spam", new string('x', Reason.MaxTextLength)).IsSuccess.ShouldBeTrue();

    [Fact]
    public void Create_TextOverMaxLength_FailsWithValidation() =>
        Reason
            .Create("Spam", new string('x', Reason.MaxTextLength + 1))
            .Errors.ShouldHaveSingleItem()
            .ShouldBeOfType<ValidationError>();

    [Fact]
    public void Create_OneCharacter_Succeeds() => Reason.Create("Other", "x").IsSuccess.ShouldBeTrue();

    [Fact]
    public void Create_BadCategoryAndBadText_ReportsBoth() => Reason.Create("Rude", "").Errors.Count.ShouldBe(2);
}
