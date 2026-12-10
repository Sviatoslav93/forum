using Forum.Moderation.Api.Features;

namespace Forum.Moderation.Api.Tests.Features;

public sealed class PostViewTests
{
    [Fact]
    public void Shorten_ShortContent_IsKeptWhole()
    {
        PostView.Shorten("Buy cheap pills").ShouldBe("Buy cheap pills");
    }

    [Fact]
    public void Shorten_ContentAtTheLimit_IsKeptWhole()
    {
        var content = new string('x', PostView.ExcerptLength);

        PostView.Shorten(content).ShouldBe(content);
    }

    [Fact]
    public void Shorten_LongContent_IsCutAtTheLimit_WithAnEllipsis()
    {
        var excerpt = PostView.Shorten(new string('x', PostView.ExcerptLength + 100));

        excerpt.Length.ShouldBe(PostView.ExcerptLength + 1);
        excerpt.ShouldEndWith("…");
    }

    [Fact]
    public void Shorten_NeverSplitsASurrogatePair()
    {
        // An emoji is two UTF-16 chars; cutting between them would leave half a character.
        var content = new string('x', PostView.ExcerptLength - 1) + "😀" + "tail";

        PostView.Shorten(content).ShouldBe(new string('x', PostView.ExcerptLength - 1) + "…");
    }
}
