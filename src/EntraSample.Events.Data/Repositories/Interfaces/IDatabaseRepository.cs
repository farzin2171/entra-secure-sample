using EntraSample.Events.Domain.Common;

namespace EntraSample.Events.Data.Repositories.Interfaces;

/// <summary>
/// Data layer: the persistence contract every entity repository extends (Constitution
/// Article III). Layers above the Data project depend on this interface — never on
/// <c>ApplicationDbContext</c> or an <see cref="IQueryable{T}"/>.
/// </summary>
/// <typeparam name="T">The entity type the repository persists.</typeparam>
/// <typeparam name="K">The entity's identifier type.</typeparam>
public interface IDatabaseRepository<T, K>
    where T : BaseEntity<K>
{
    /// <summary>Returns the entity with the given identifier, or <see langword="null"/> when none exists.</summary>
    /// <param name="id">The identifier to look up.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    Task<T?> GetByIdAsync(K id, CancellationToken cancellationToken = default);

    /// <summary>Returns every entity.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    Task<IReadOnlyList<T>> ListAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns the entities matching the specification.</summary>
    /// <param name="specification">The filter to apply.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    Task<IReadOnlyList<T>> ListAsync(ISpecification<T, K> specification, CancellationToken cancellationToken = default);

    /// <summary>Persists a new entity.</summary>
    /// <param name="entity">The entity to add.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The persisted entity.</returns>
    Task<T> AddAsync(T entity, CancellationToken cancellationToken = default);

    /// <summary>Persists changes to an existing entity.</summary>
    /// <param name="entity">The entity to update.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    Task UpdateAsync(T entity, CancellationToken cancellationToken = default);

    /// <summary>Permanently removes an entity.</summary>
    /// <param name="entity">The entity to delete.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    Task DeleteAsync(T entity, CancellationToken cancellationToken = default);

    /// <summary>Counts the entities matching the specification.</summary>
    /// <param name="specification">The filter to apply.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    Task<int> CountAsync(ISpecification<T, K> specification, CancellationToken cancellationToken = default);
}
