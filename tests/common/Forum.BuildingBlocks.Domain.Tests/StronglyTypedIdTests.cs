namespace Forum.BuildingBlocks.Domain.Tests;

public class StronglyTypedIdTests
{
    [Fact]
    public void New_ReturnsDistinctValues()
    {
        TestId.New().ShouldNotBe(TestId.New());
    }

    [Fact]
    public void From_KeepsValue()
    {
        var value = Guid.NewGuid();

        TestId.From(value).Value.ShouldBe(value);
    }

    [Fact]
    public void Equality_IsByValue()
    {
        var value = Guid.NewGuid();

        TestId.From(value).ShouldBe(TestId.From(value));
    }

    [Fact]
    public void From_IsReachableGenerically()
    {
        var value = Guid.NewGuid();

        Create<TestId>(value).Value.ShouldBe(value);
    }

    private static TId Create<TId>(Guid value)
        where TId : IStronglyTypedId<TId> => TId.From(value);
}
