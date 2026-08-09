using EntraSample.Events.Data.Repositories.Interfaces;
using EntraSample.Events.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EntraSample.Events.Data.Repositories.Database;

/// <summary>
/// Data layer: the shared EF Core implementation of <see cref="IDatabaseRepository{T, K}"/>
/// (Constitution Article III). Concrete repositories extend this class and add named query
/// methods; the <c>ApplicationDbContext</c> never leaves this assembly.
/// </summary>
/// <typeparam name="T">The entity type the repository persists.</typeparam>
/// <typeparam name="K">The entity's identifier type.</typeparam>
public abstract class BaseRepository<T, K> : IDatabaseRepository<T, K>
    where T : BaseEntity<K>
{
    /// <summary>Creates the repository over the given context.</summary>
    /// <param name="context">The EF Core context, supplied by the Data layer's DI module.</param>
    protected BaseRepository(ApplicationDbContext context)
    {
        Context = context;
    }

    /// <summary>The EF Core context. Protected so it stays inside the Data assembly.</summary>
    protected ApplicationDbContext Context { get; }

    /// <inheritdoc />
    public virtual async Task<T?> GetByIdAsync(K id, CancellationToken cancellationToken = default) =>
        await Context.Set<T>().FindAsync([id], cancellationToken);

    /// <inheritdoc />
    public virtual async Task<IReadOnlyList<T>> ListAllAsync(CancellationToken cancellationToken = default) =>
        await Context.Set<T>().ToListAsync(cancellationToken);

    /// <inheritdoc />
    public virtual async Task<IReadOnlyList<T>> ListAsync(
        ISpecification<T, K> specification,
        CancellationToken cancellationToken = default) =>
        await Context.Set<T>().Where(specification.Criteria).ToListAsync(cancellationToken);

    /// <inheritdoc />
    public virtual async Task<T> AddAsync(T entity, CancellationToken cancellationToken = default)
    {
        Context.Set<T>().Add(entity);
        await Context.SaveChangesAsync(cancellationToken);
        return entity;
    }

    /// <inheritdoc />
    public virtual async Task UpdateAsync(T entity, CancellationToken cancellationToken = default)
    {
        Context.Set<T>().Update(entity);
        await Context.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public virtual async Task DeleteAsync(T entity, CancellationToken cancellationToken = default)
    {
        Context.Set<T>().Remove(entity);
        await Context.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public virtual async Task<int> CountAsync(
        ISpecification<T, K> specification,
        CancellationToken cancellationToken = default) =>
        await Context.Set<T>().CountAsync(specification.Criteria, cancellationToken);
}
