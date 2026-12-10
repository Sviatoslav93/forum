# DDD building blocks in `src/common/`

## Context

The services to come (Discussions, Moderation, Content Assessment) must follow DDD + CQRS + event-driven design (CLAUDE.md). Today `src/common/` holds only `Forum.ServiceDefaults`. Every service would otherwise reinvent entity equality, domain-event collection, IDs and handler shapes. This change adds small, dependency-light building blocks that each bounded context references.

Decisions made with the user:
- Value objects are **records only**: no `ValueObject` base class. The convention goes in the README of the domain project.
- In scope: domain blocks, strongly typed IDs, CQRS abstractions, integration-event contract.
- `Result` comes from `Sviatoslav93.FunctionalPrimitives` 1.0.1 (net8.0). It has only `Result<T>` (namespace `FunctionalPrimitives.Monads.Results`). Commands with no payload return `Result<Unit>` (`FunctionalPrimitives.Unit`).

## Branch

`feat/ddd-building-blocks`. Commit / PR title: `feat(common): add DDD and CQRS building blocks`.

## New projects

All are plain `Microsoft.NET.Sdk` class libraries, no `Version` in `PackageReference`, registered in `Forum.slnx` under `/src/common/` or `/tests/common/`.

### 1. `src/common/Forum.BuildingBlocks.Domain` (no package references)

Namespace `Forum.BuildingBlocks.Domain`.

- `IDomainEvent`: marker for facts raised inside an aggregate (glossary §6: stays inside one context). Past-tense records, e.g. `sealed record ReportFiled(...) : IDomainEvent`.
- `IStronglyTypedId<TSelf>`: `Guid Value { get; }`, `static abstract TSelf From(Guid value)`. The static member lets EF value converters and JSON converters be written once, generically, later.
  Convention, shown in the README and in tests:
  ```csharp
  public readonly record struct ReportId(Guid Value) : IStronglyTypedId<ReportId>
  {
      public static ReportId New() => new(Guid.CreateVersion7());
      public static ReportId From(Guid value) => new(value);
  }
  ```
- `Entity<TId> where TId : notnull`: `TId Id { get; }` set in the protected ctor. There is also a protected parameterless ctor for EF. Identity equality: same runtime type and same `Id`. It implements `IEquatable<Entity<TId>>`, `Equals(object)`, `GetHashCode` (from `Id`), and `==` / `!=`.
- `IAggregateRoot` (non-generic, so infrastructure can find aggregates in the EF `ChangeTracker`): `IReadOnlyList<IDomainEvent> DomainEvents { get; }` and `void ClearDomainEvents()`.
- `AggregateRoot<TId> : Entity<TId>, IAggregateRoot`: a private `List<IDomainEvent>` and `protected void Raise(IDomainEvent domainEvent)`.
- `README.md`: the value-object convention. A VO is a `sealed record` (or a `readonly record struct` for a single value) with a private ctor and a `static Result<T> Create(...)` that validates and returns `ValidationError` on failure. A VO that holds a collection overrides `Equals` / `GetHashCode` on the record (`SequenceEqual`), because record equality compares references for collections.

Dispatching domain events (EF `SaveChanges` interceptor or outbox) is infrastructure. It comes with the first service that persists an aggregate.

### 2. `src/common/Forum.BuildingBlocks.Application`

References `Sviatoslav93.FunctionalPrimitives` (add `<PackageVersion Version="1.0.1">` under a new `<!-- Building blocks -->` group in `Directory.Packages.props`). Namespace `Forum.BuildingBlocks.Application`. No mediator library: handlers are resolved from DI and called directly by endpoints.

- `ICommand<TResponse>`, and `ICommand : ICommand<Unit>`.
- `IQuery<TResponse>`.
- `ICommandHandler<in TCommand, TResponse> where TCommand : ICommand<TResponse>`: `Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken)`.
- `ICommandHandler<in TCommand> : ICommandHandler<TCommand, Unit> where TCommand : ICommand`.
- `IQueryHandler<in TQuery, TResponse>`: the same shape.

It does not reference the Domain project. Nothing in it needs domain types.

### 3. `src/common/Forum.Contracts` (no references: the published language stays dependency-free)

Glossary §1 already names it as the shared kernel. Namespace `Forum.Contracts`.

- `IIntegrationEvent`: `Guid EventId { get; }` and `DateTimeOffset OccurredAt { get; }`. Both are needed by the outbox and inbox (glossary §6, *Message ID*).
- `UserId` / `PostId` and the concrete events (`UserBlocked`, …) are **not** added now. They enter the code with the service that publishes them ("a new term enters the glossary before it enters the code" and the code follows the need).

### 4. `tests/common/Forum.BuildingBlocks.Domain.Tests` (TDD: written first)

Same csproj shape as [Forum.Bff.IntegrationTests.csproj](tests/Frontend/Forum.Bff.IntegrationTests/Forum.Bff.IntegrationTests.csproj), minus `Mvc.Testing`, plus a reference to the Domain project. Test doubles (`TestId`, `TestAggregate`, `OtherAggregate`, `SomethingHappened`) live in the test project.

- `EntityTests`: same type and same id → equal, `==` true, same hash; different ids → not equal; same id but different entity types → not equal; compared to null → false.
- `AggregateRootTests`: a new aggregate has no events; `Raise` adds events in order; `ClearDomainEvents` empties the list; `DomainEvents` cannot be cast back to a mutable list (it is exposed with `AsReadOnly()`).
- `StronglyTypedIdTests`: `New()` gives distinct values; `From(g).Value == g`; equality by value.

Application and Contracts are interfaces only. They get no tests of their own: the first handlers will exercise them.

## Analyzer risks (TreatWarningsAsErrors + AnalysisMode=Recommended)

- An empty marker interface (`IDomainEvent`, `ICommand<T>`, `IQuery<T>`) may trigger CA1040. If it does, suppress it in `src/common/.editorconfig`, scoped to those projects (`dotnet_diagnostic.CA1040.severity = none`, with a comment: marker interfaces are intended for CQRS/DDD). Do not add members only to silence the rule.
- `IStronglyTypedId<TSelf>.From` is a static abstract member, so CA1000 does not apply. Check the build output anyway.
- Generic `HandleAsync` with `CancellationToken` last satisfies CA1068.

## Docs

- `docs/glossary.md` §6: add rows for **Entity**, **Aggregate root**, **Value object** (a record, no base class) and **Strongly typed ID**, in the existing table format.
- `CLAUDE.md`: replace the outdated "scaffolding stage" sentence with one line that points to the building-block projects.

## Verification

```bash
dotnet tool restore
dotnet build Forum.slnx -c Release        # must pass with warnings-as-errors
dotnet test Forum.slnx -c Release --filter "FullyQualifiedName~Forum.BuildingBlocks"
dotnet test Forum.slnx -c Release         # whole suite still green (integration tests need Docker)
dotnet csharpier check .
```
