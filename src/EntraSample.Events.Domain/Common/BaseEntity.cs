namespace EntraSample.Events.Domain.Common;

/// <summary>
/// Domain layer: the base type every persisted entity extends (Constitution Article III).
/// Carries only identity; behavior and invariants belong to the concrete entity.
/// </summary>
/// <typeparam name="T">The identifier type — <see cref="Guid"/> or <see cref="int"/>.</typeparam>
public abstract class BaseEntity<T>
{
    /// <summary>The entity's unique identifier, assigned on creation and immutable afterwards.</summary>
    public T Id { get; protected set; } = default!;
}
