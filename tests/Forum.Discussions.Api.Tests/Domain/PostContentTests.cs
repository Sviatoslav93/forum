using Forum.Discussions.Api.Domain.Posts;
using FunctionalPrimitives.Errors;

namespace Forum.Discussions.Api.Tests.Domain;

public class PostContentTests
{
    [Theory]
    [InlineData("a")]
    [InlineData("Hello, forum!")]
    public void Create_WithText_Succeeds(string text)
    {
        var result = PostContent.Create(text);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Value.ShouldBe(text);
    }

    [Fact]
    public void Create_AtMaxLength_Succeeds()
    {
        var result = PostContent.Create(new string('x', PostContent.MaxLength));

        result.IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_Blank_FailsWithValidationError(string? text)
    {
        var result = PostContent.Create(text);

        result.Errors.ShouldHaveSingleItem().ShouldBeOfType<ValidationError>();
    }

    [Fact]
    public void Create_OverMaxLength_FailsWithValidationError()
    {
        var result = PostContent.Create(new string('x', PostContent.MaxLength + 1));

        result.Errors.ShouldHaveSingleItem().ShouldBeOfType<ValidationError>();
    }

    [Theory]
    [InlineData("hi\0there")]
    [InlineData("\0")]
    public void Create_WithNulCharacter_FailsWithValidationError(string text)
    {
        // PostgreSQL text and jsonb cannot store U+0000.
        var result = PostContent.Create(text);

        result.Errors.ShouldHaveSingleItem().ShouldBeOfType<ValidationError>();
    }

    [Fact]
    public void Create_WithLineBreaksAndTabs_Succeeds()
    {
        var result = PostContent.Create("line one\r\nline two\tend");

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Equality_IsByValue()
    {
        PostContent.Create("same").Value.ShouldBe(PostContent.Create("same").Value);
    }
}
