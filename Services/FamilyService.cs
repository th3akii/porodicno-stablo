using PorodicnoStablo.Models;

namespace PorodicnoStablo.Services;

// Tree rules live here, not in the repository, so they survive the move to a database.
public sealed class FamilyService(IPersonRepository repository)
{
    private const int MaxNameLength = 40;

    public Task<IReadOnlyList<Person>> GetAllAsync() => repository.GetAllAsync();

    /// <summary>The relatives that must be re-pointed when one person is removed, and whether that splits the tree.</summary>
    public sealed record RemovalPlan(IReadOnlyList<Person> Updated, bool SplitsTree);

    /// <summary>
    /// Removing a person deletes only that person. Their spouse becomes a primary of their own and inherits the
    /// children, so a couple's children stay linked. Without a spouse the children lose their parent link.
    /// SplitsTree is true when the removal leaves more disconnected pieces than before.
    /// </summary>
    /// <exception cref="ArgumentException">No such person.</exception>
    public static RemovalPlan PlanRemoval(IReadOnlyList<Person> all, int id)
    {
        if (all.All(p => p.Id != id)) throw new ArgumentException("No such person.");
        var spouse = all.FirstOrDefault(p => p.SpouseOfId == id);
        var remaining = all.Where(p => p.Id != id)
            .Select(p => p.SpouseOfId == id ? p with { SpouseOfId = null }
                : p.ParentId == id ? p with { ParentId = spouse?.Id }
                : p)
            .ToList();
        return new([.. remaining.Except(all)], Components(remaining) > Components(all));
    }

    private static int Components(IReadOnlyList<Person> people)
    {
        var root = people.ToDictionary(p => p.Id, p => p.Id);
        int Find(int x) => root[x] == x ? x : root[x] = Find(root[x]);
        foreach (var p in people)
            foreach (var other in new[] { p.ParentId, p.SpouseOfId })
                if (other is { } o && root.ContainsKey(o)) root[Find(p.Id)] = Find(o);
        return people.Count(p => Find(p.Id) == p.Id);
    }

    /// <exception cref="ArgumentException">No such person.</exception>
    public async Task RemoveAsync(int id)
    {
        var plan = PlanRemoval(await repository.GetAllAsync(), id);
        await repository.RemoveAsync(id, plan.Updated);
    }

    /// <exception cref="ArgumentException">The person is invalid or cannot be placed where requested.</exception>
    public async Task<Person> AddAsync(NewPerson input)
    {
        var person = input with { FirstName = input.FirstName.Trim(), LastName = input.LastName.Trim() };
        Validate(person.FirstName, person.LastName, person.Gender);

        var all = await repository.GetAllAsync();
        var hasParent = person.ParentId is not null;
        var hasSpouse = person.SpouseOfId is not null;
        var hasChild = person.ParentOfId is not null;

        // The first person has no relation; everyone after is exactly a child, a spouse or a parent of one existing person.
        var relations = new[] { hasParent, hasSpouse, hasChild }.Count(r => r);
        if (all.Count == 0 ? relations != 0 : relations != 1)
            throw new ArgumentException("A person must be a child, spouse or parent of an existing person.");

        if (hasParent && all.FirstOrDefault(p => p.Id == person.ParentId) is not { SpouseOfId: null })
            throw new ArgumentException("Children attach to the blood relative of a couple.");

        if (hasSpouse && (all.FirstOrDefault(p => p.Id == person.SpouseOfId) is not { SpouseOfId: null }
                          || all.Any(p => p.SpouseOfId == person.SpouseOfId)))
            throw new ArgumentException("That person already has a spouse.");

        // Only a person with no parent can get one (spouses included), so nobody ever has more than two:
        // a parent plus that parent's spouse.
        if (hasChild && all.FirstOrDefault(p => p.Id == person.ParentOfId) is not { ParentId: null })
            throw new ArgumentException("That person already has parents.");

        return await repository.AddAsync(person);
    }

    /// <exception cref="ArgumentException">No such person, or the details are invalid.</exception>
    public async Task UpdateAsync(int id, string firstName, string lastName, Gender gender)
    {
        firstName = firstName.Trim();
        lastName = lastName.Trim();
        Validate(firstName, lastName, gender);
        if ((await repository.GetAllAsync()).FirstOrDefault(p => p.Id == id) is not { } existing)
            throw new ArgumentException("No such person.");
        await repository.UpdateAsync(existing with { FirstName = firstName, LastName = lastName, Gender = gender });
    }

    private static void Validate(string firstName, string lastName, Gender gender)
    {
        if (firstName.Length is 0 or > MaxNameLength || lastName.Length is 0 or > MaxNameLength)
            throw new ArgumentException("Name is empty or too long.");
        if (!Enum.IsDefined(gender))
            throw new ArgumentException("Unknown gender.");
    }
}
