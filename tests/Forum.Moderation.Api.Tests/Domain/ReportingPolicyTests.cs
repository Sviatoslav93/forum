using Forum.Moderation.Api.Domain.Reports;
using FunctionalPrimitives.Errors;

namespace Forum.Moderation.Api.Tests.Domain;

public sealed class ReportingPolicyTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void Create_PositiveThreshold_Succeeds(int threshold) =>
        ReportingPolicy.Create(threshold).Value.BlockThreshold.ShouldBe(threshold);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_ThresholdBelowOne_FailsWithValidation(int threshold) =>
        ReportingPolicy.Create(threshold).Errors.ShouldHaveSingleItem().ShouldBeOfType<ValidationError>();

    [Fact]
    public void Create_WithoutAssessment_CountsReportsAtOnce() =>
        ReportingPolicy.Create(5).Value.AssessReports.ShouldBeFalse();

    [Fact]
    public void Create_WithAssessment_WaitsForTheAssessment() =>
        ReportingPolicy.Create(5, assessReports: true).Value.AssessReports.ShouldBeTrue();
}
