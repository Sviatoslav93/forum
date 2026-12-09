namespace Forum.BuildingBlocks.Domain.Tests;

public class EntityTests
{
    [Fact]
    public void Equals_SameTypeAndSameId_AreEqual()
    {
        var id = TestId.New();
        var a = new TestAggregate(id);
        var b = new TestAggregate(id);

        a.Equals(b).ShouldBeTrue();
        (a == b).ShouldBeTrue();
        (a != b).ShouldBeFalse();
        a.GetHashCode().ShouldBe(b.GetHashCode());
    }

    [Fact]
    public void Equals_DifferentIds_AreNotEqual()
    {
        var a = new TestAggregate(TestId.New());
        var b = new TestAggregate(TestId.New());

        a.Equals(b).ShouldBeFalse();
        (a == b).ShouldBeFalse();
        (a != b).ShouldBeTrue();
    }

    [Fact]
    public void Equals_SameIdButDifferentTypes_AreNotEqual()
    {
        var id = TestId.New();
        Entity<TestId> a = new TestAggregate(id);
        Entity<TestId> b = new OtherAggregate(id);

        a.Equals(b).ShouldBeFalse();
        (a == b).ShouldBeFalse();
    }

    [Fact]
    public void Equals_Null_IsFalse()
    {
        var a = new TestAggregate(TestId.New());

        a.Equals(null).ShouldBeFalse();
        (a == null).ShouldBeFalse();
        (null == a).ShouldBeFalse();
    }

    [Fact]
    public void EqualityOperator_BothNull_IsTrue()
    {
        TestAggregate? a = null;
        TestAggregate? b = null;

        (a == b).ShouldBeTrue();
    }
}
