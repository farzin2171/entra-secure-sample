using System.Linq.Expressions;

namespace EntraSample.Events.Domain.Common;

/// <summary>
/// Domain layer: a named, reusable query criterion. Repositories accept specifications so that
/// filtering logic crosses the layer boundary as an object, never as an
/// <see cref="IQueryable{T}"/> (Constitution Article III).
/// </summary>
/// <typeparam name="T">The entity type the specification selects.</typeparam>
/// <typeparam name="K">The entity's identifier type.</typeparam>
public interface ISpecification<T, K>
    where T : BaseEntity<K>
{
    /// <summary>The filter expression the repository applies to the entity set.</summary>
    Expression<Func<T, bool>> Criteria { get; }
}
