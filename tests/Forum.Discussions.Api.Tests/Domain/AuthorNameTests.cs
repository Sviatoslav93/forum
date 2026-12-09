using Forum.Discussions.Api.Domain.Posts;
using FunctionalPrimitives.Errors;

namespace Forum.Discussions.Api.Tests.Domain;

public class AuthorNameTests
{
    [Fact]
    public void Create_WithName_Succeeds()
    {
        var result = AuthorName.Create("alice@forum.test");

        result.Value.Value.ShouldBe("alice@forum.test");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Create_Blank_FailsWithValidationError(string? name)
    {
        var result = AuthorName.Create(name);

        result.Errors.ShouldHaveSingleItem().ShouldBeOfType<ValidationError>();
    }

    [Fact]
    public void Create_OverMaxLength_FailsWithValidationError()
    {
        var result = AuthorName.Create(new string('x', AuthorName.MaxLength + 1));

        result.Errors.ShouldHaveSingleItem().ShouldBeOfType<ValidationError>();
    }

    [Fact]
    public void Create_WithNulCharacter_FailsWithValidationError()
    {
        var result = AuthorName.Create("alice\0@forum.test");

        result.Errors.ShouldHaveSingleItem().ShouldBeOfType<ValidationError>();
    }
}
