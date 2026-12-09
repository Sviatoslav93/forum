using Forum.Moderation.Api.Domain.Reports;
using FunctionalPrimitives.Errors;

namespace Forum.Moderation.Api.Tests.Domain;

public sealed class AssessmentTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_Violation_NamesTheRule_AndTheRulesVersion()
    {
        var assessment = Assessment.Create(violates: true, ruleId: "R3", rationale: "An advert.", Now).Value;

        assessment.Violates.ShouldBeTrue();
        assessment.RuleId.ShouldBe("R3");
        assessment.Rationale.ShouldBe("An advert.");
        assessment.RulesVersion.ShouldBe(ForumRules.Version);
        assessment.AssessedAt.ShouldBe(Now);
    }

    [Fact]
    public void Create_NoViolation_DropsAnyRule()
    {
        var assessment = Assessment.Create(violates: false, ruleId: "R1", rationale: "Harmless.", Now).Value;

        assessment.Violates.ShouldBeFalse();
        assessment.RuleId.ShouldBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("R9")]
    public void Create_ViolationWithoutAKnownRule_FailsWithValidation(string? ruleId) =>
        Assessment
            .Create(violates: true, ruleId, rationale: "Bad.", Now)
            .Errors.ShouldHaveSingleItem()
            .ShouldBeOfType<ValidationError>();

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void Create_WithoutARationale_FailsWithValidation(string? rationale) =>
        Assessment
            .Create(violates: false, ruleId: null, rationale, Now)
            .Errors.ShouldHaveSingleItem()
            .ShouldBeOfType<ValidationError>();

    [Fact]
    public void Create_RationaleTooLong_FailsWithValidation() =>
        Assessment
            .Create(violates: false, ruleId: null, new string('x', Assessment.MaxRationaleLength + 1), Now)
            .Errors.ShouldHaveSingleItem()
            .ShouldBeOfType<ValidationError>();

    [Fact]
    public void Create_TruncatesTheTimeToMicroseconds() =>
        Assessment.Create(violates: false, ruleId: null, "Fine.", Now.AddTicks(7)).Value.AssessedAt.ShouldBe(Now);

    [Fact]
    public void ForumRules_HaveFiveNumberedRules() =>
        ForumRules.All.Select(rule => rule.Id).ShouldBe(["R1", "R2", "R3", "R4", "R5"]);
}
