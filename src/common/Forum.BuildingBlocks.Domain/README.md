# Forum.BuildingBlocks.Domain

DDD building blocks shared by every bounded context. No dependencies.

| Type | Use |
|------|-----|
| `Entity<TId>` | An object with identity. Equal when the type and `Id` match. |
| `AggregateRoot<TId>` | The entry point of an aggregate. Call `Raise(...)` to record a domain event. |
| `IAggregateRoot` | Lets infrastructure find aggregates and collect their `DomainEvents`. |
| `IDomainEvent` | A past-tense fact inside one context: `sealed record ReportSubmitted(...) : IDomainEvent`. |
| `IStronglyTypedId<TSelf>` | A `Guid` wrapped in its own type. |
| `IRepository<T>` | Loads and stages one kind of aggregate; exposes the `UnitOfWork` that saves it. |
| `IUnitOfWork` | Saves the staged changes in one transaction. The service's DbContext implements it. |

## Repositories and the unit of work

A repository interface lives in the domain, one per aggregate, and extends `IRepository<T>`. It is named for
the collection it holds, without a `Repository` suffix (`IPosts`, `IReportedUsers`), like the read-model stores
below. Its methods load and stage (`Add`, `Store`); none of them saves. The handler saves once it has made its changes:

```csharp
posts.Add(post);
await posts.UnitOfWork.SaveChangesAsync(cancellationToken);
```

The DbContext is the unit of work, so saving also writes the outbox rows for the aggregates' events, in the same
transaction. Where concurrent saves are expected, `TrySaveChangesAsync` returns false instead of throwing, and
the handler loads the aggregate again and retries.

Read models kept by consumers (copies of another context's data, written with idempotent SQL) are not
aggregates and do not use `IRepository<T>`. Queries read the DbContext directly.

## Strongly typed IDs

```csharp
public readonly record struct ReportId(Guid Value) : IStronglyTypedId<ReportId>
{
    public static ReportId New() => new(Guid.CreateVersion7());

    public static ReportId From(Guid value) => new(value);
}
```

## Value objects

There is no `ValueObject` base class. A value object is a record:

- a `sealed record`, or a `readonly record struct` when it wraps a single value;
- a private constructor and a `static Result<T> Create(...)` that validates its input and returns a
  `ValidationError` on failure (`Sviatoslav93.FunctionalPrimitives`); it never throws for bad input;
- immutable: change it by creating a new one (`with` or `Create`).

```csharp
public sealed record PostContent
{
    public const int MaxLength = 5000;

    private PostContent(string value) => Value = value;

    public string Value { get; }

    public static Result<PostContent> Create(string? value) =>
        string.IsNullOrWhiteSpace(value) || value.Length > MaxLength
            ? Result.Failure<PostContent>(new ValidationError($"Post content must be 1-{MaxLength} characters."))
            : Result.Success(new PostContent(value));
}
```

Record equality compares collections by reference. A value object that holds a collection must override
`Equals` and `GetHashCode` itself (for example with `SequenceEqual`).
