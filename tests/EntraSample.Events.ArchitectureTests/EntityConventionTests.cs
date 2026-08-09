using EntraSample.Events.Data.Repositories.Database;
using EntraSample.Events.Domain.Common;
using FluentAssertions;

namespace EntraSample.Events.ArchitectureTests;

/// <summary>
/// Constitution Article III / VI: every entity persisted through a repository derives from
/// <see cref="BaseEntity{T}"/>. The generic constraint on <c>BaseRepository&lt;T, K&gt;</c>
/// enforces this at compile time; this test re-verifies it against the built binaries so the
/// rule survives any future loosening of that constraint.
/// </summary>
public class EntityConventionTests
{
    [Fact]
    public void EveryRepositoryEntity_DerivesFromBaseEntity()
    {
        var repositoryTypes = AssemblyCatalogue.Data.GetTypes()
            .Where(type => !type.IsAbstract && GetBaseRepositoryArguments(type) is not null);

        var offenders = new List<string>();

        foreach (var repositoryType in repositoryTypes)
        {
            var arguments = GetBaseRepositoryArguments(repositoryType)!;
            var entityType = arguments[0];
            var keyType = arguments[1];
            var expectedBase = typeof(BaseEntity<>).MakeGenericType(keyType);

            if (!expectedBase.IsAssignableFrom(entityType))
            {
                offenders.Add($"{repositoryType.Name} persists {entityType.Name}, which does not derive from BaseEntity<{keyType.Name}>");
            }
        }

        offenders.Should().BeEmpty("every persisted entity must extend BaseEntity<> (Article III)");
    }

    private static Type[]? GetBaseRepositoryArguments(Type type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(BaseRepository<,>))
            {
                return current.GetGenericArguments();
            }
        }

        return null;
    }
}
