namespace Forum.BuildingBlocks.Domain.Tests;

internal readonly record struct TestId(Guid Value) : IStronglyTypedId<TestId>
{
    public static TestId New() => new(Guid.CreateVersion7());

    public static TestId From(Guid value) => new(value);
}

internal sealed record SomethingHappened(int Number) : IDomainEvent;

internal sealed class TestAggregate(TestId id) : AggregateRoot<TestId>(id)
{
    public void DoSomething(int number) => Raise(new SomethingHappened(number));
}

internal sealed class OtherAggregate(TestId id) : AggregateRoot<TestId>(id);
