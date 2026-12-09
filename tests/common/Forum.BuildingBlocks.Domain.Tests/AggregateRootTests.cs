namespace Forum.BuildingBlocks.Domain.Tests;

public class AggregateRootTests
{
    [Fact]
    public void DomainEvents_NewAggregate_IsEmpty()
    {
        var aggregate = new TestAggregate(TestId.New());

        aggregate.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void Raise_AddsEventsInOrder()
    {
        var aggregate = new TestAggregate(TestId.New());

        aggregate.DoSomething(1);
        aggregate.DoSomething(2);

        aggregate.DomainEvents.ShouldBe([new SomethingHappened(1), new SomethingHappened(2)]);
    }

    [Fact]
    public void ClearDomainEvents_RemovesAllEvents()
    {
        var aggregate = new TestAggregate(TestId.New());
        aggregate.DoSomething(1);

        aggregate.ClearDomainEvents();

        aggregate.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void DomainEvents_CannotBeCastToMutableList()
    {
        var aggregate = new TestAggregate(TestId.New());
        aggregate.DoSomething(1);

        aggregate.DomainEvents.ShouldNotBeAssignableTo<List<IDomainEvent>>();
    }

    [Fact]
    public void DomainEvents_ExposedThroughIAggregateRoot()
    {
        var aggregate = new TestAggregate(TestId.New());
        aggregate.DoSomething(1);

        var root = aggregate.ShouldBeAssignableTo<IAggregateRoot>();
        root.DomainEvents.Count.ShouldBe(1);
    }
}
