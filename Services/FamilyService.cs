using PorodicnoStablo.Models;

namespace PorodicnoStablo.Services;

// Tree rules live here, not in the repository, so they survive the move to a database.
public sealed class FamilyService(IPersonRepository repository)
{
    private const int MaxNameLength = 40;

    public Task<IReadOnlyList<Person>> GetAllAsync() => repository.GetAllAsync();

    /// <summary>
    /// Everyone removed along with a person: their spouse and descendants. A removed spouse also takes their own
    /// ancestors with them, as long as nobody else descends from those ancestors.
    /// </summary>
    public static IReadOnlyList<Person> Subtree(IReadOnlyList<Person> all, int id)
    {
        var byId = all.ToDictionary(p => p.Id);
        var removed = new HashSet<int>();
        if (byId.TryGetValue(id, out var start)) Collect(start, start.SpouseOfId is not null);
        return [.. all.Where(p => removed.Contains(p.Id))];

        void Collect(Person person, bool withAncestors)
        {
            if (!removed.Add(person.Id)) return;
            foreach (var spouse in all.Where(p => p.SpouseOfId == person.Id)) Collect(spouse, true);
            foreach (var child in all.Where(p => p.ParentId == person.Id)) Collect(child, false);
            if (withAncestors && person.ParentId is { } parentId
                && all.All(p => p.ParentId != parentId || removed.Contains(p.Id)))
                Collect(byId[parentId], true);
        }
    }

    /// <exception cref="ArgumentException">No such person.</exception>
    public async Task RemoveAsync(int id)
    {
        var removed = Subtree(await repository.GetAllAsync(), id);
        if (removed.Count == 0) throw new ArgumentException("No such person.");
        await repository.RemoveAsync(removed.Select(p => p.Id).ToHashSet());
    }

    /// <exception cref="ArgumentException">The person is invalid or cannot be placed where requested.</exception>
    public async Task<Person> AddAsync(NewPerson input)
    {
        var person = input with { FirstName = input.FirstName.Trim(), LastName = input.LastName.Trim() };
        if (person.FirstName.Length is 0 or > MaxNameLength || person.LastName.Length is 0 or > MaxNameLength)
            throw new ArgumentException("Name is empty or too long.");
        if (!Enum.IsDefined(person.Gender))
            throw new ArgumentException("Unknown gender.");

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
}
