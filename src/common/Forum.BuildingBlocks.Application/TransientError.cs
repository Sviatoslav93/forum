using FunctionalPrimitives.Errors;

namespace Forum.BuildingBlocks.Application;

/// <summary>
/// A failure that may not happen again, such as an unusable answer from an external service. A consumer that
/// returns only transient errors (or <see cref="ConflictError"/>s) is tried again before its message is
/// dead-lettered; any other failed result is dead-lettered at once.
/// </summary>
public sealed record TransientError(string Message) : Error(Message, "Transient");
