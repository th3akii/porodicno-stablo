using Chetah.Generated;
using PorodicnoStablo.Models;

namespace PorodicnoStablo.Services;

// Tree rules live here, not in the repository: a mother is female, a father is male, a person has at most one
// spouse, and the couple's children keep both parents.
public sealed class FamilyService
{
    private readonly IPersonRepository repository;

    public FamilyService(IPersonRepository repository)
    {
        this.repository = repository;
    }

    private const int MaxNameLength = 40;
    private static readonly string Female = nameof(Gender.Female), Male = nameof(Gender.Male);

    public Task<IReadOnlyList<PersonRow>> GetAllAsync() => repository.GetAllAsync();

    /// <summary>The relatives that must be re-pointed when one person is removed, and whether that splits the tree.</summary>
    public sealed record RemovalPlan(IReadOnlyList<PersonRow> Updated, bool SplitsTree);

    /// <summary>
    /// Removing a person deletes only that person: their children keep the other parent, and their spouse becomes
    /// a primary of their own. SplitsTree is true when the removal leaves more disconnected pieces than before.
    /// </summary>
    /// <exception cref="ArgumentException">No such person.</exception>
    public static RemovalPlan PlanRemoval(IReadOnlyList<PersonRow> all, long id)
    {
        if (all.All(p => p.Id != id)) throw new ArgumentException("No such person.");
        var remaining = all.Where(p => p.Id != id)
            .Select(p => p with
            {
                MotherId = p.MotherId == id ? null : p.MotherId,
                FatherId = p.FatherId == id ? null : p.FatherId,
                SpouseOfId = p.SpouseOfId == id ? null : p.SpouseOfId,
            })
            .ToList();
        return new RemovalPlan(remaining.Except(all).ToList(), Components(remaining) > Components(all));
    }

    private static int Components(IReadOnlyList<PersonRow> people)
    {
        var root = people.ToDictionary(p => p.Id, p => p.Id);
        long Find(long x) => root[x] == x ? x : root[x] = Find(root[x]);
        foreach (var p in people)
            foreach (long? other in new[] { p.MotherId, p.FatherId, p.SpouseOfId })
                if (other != null && root.ContainsKey(other.Value)) root[Find(p.Id)] = Find(other.Value);
        return people.Count(p => Find(p.Id) == p.Id);
    }

    /// <exception cref="ArgumentException">No such person.</exception>
    public async Task RemoveAsync(long id)
    {
        var plan = PlanRemoval(await repository.GetAllAsync(), id);
        await repository.RemoveAsync(id, plan.Updated);
    }

    /// <summary>Adds the first person (no relations) or, once the tree has people, a spouse (SpouseOfId set).</summary>
    /// <exception cref="ArgumentException">The person is invalid or cannot be placed where requested.</exception>
    public async Task<PersonRow> AddAsync(PersonRow input)
    {
        var (person, all) = await PrepareAsync(input);
        if (person.MotherId is not null || person.FatherId is not null)
            throw new ArgumentException("Use AddChildAsync to add a child.");

        if (person.SpouseOfId == null)
        {
            if (all.Count != 0) throw new ArgumentException("A person must be a child, spouse or parent of an existing person.");
            return await repository.AddAsync(person);
        }

        long partnerId = person.SpouseOfId.Value;
        var partner = all.FirstOrDefault(p => p.Id == partnerId);
        if (partner == null || partner.SpouseOfId != null || all.Any(p => p.SpouseOfId == partnerId))
            throw new ArgumentException("That person already has a spouse.");

        // Existing children of the partner gain the new spouse as their other parent, which needs a mother and a father.
        var children = all.Where(p => p.MotherId == partnerId || p.FatherId == partnerId).ToList();
        if (children.Count > 0 && partner.Gender == person.Gender)
            throw new ArgumentException("Children need a mother and a father.");

        var added = await repository.AddAsync(person);
        foreach (var child in children) await repository.UpdateAsync(WithParent(child, added));
        return added;
    }

    /// <summary>Adds a child of <paramref name="parentId"/> and of that person's spouse, if any.</summary>
    /// <exception cref="ArgumentException">The person is invalid or cannot be placed where requested.</exception>
    public async Task<PersonRow> AddChildAsync(PersonRow input, long parentId)
    {
        var (person, all) = await PrepareAsync(input);
        if (person.MotherId is not null || person.FatherId is not null || person.SpouseOfId is not null)
            throw new ArgumentException("A child has no relations of its own yet.");
        var parent = all.FirstOrDefault(p => p.Id == parentId);
        if (parent == null || parent.SpouseOfId != null)
            throw new ArgumentException("Children attach to the blood relative of a couple.");

        var (mother, father) = Parents(parent, all.FirstOrDefault(p => p.SpouseOfId == parentId));
        return await repository.AddAsync(person with { MotherId = mother, FatherId = father });
    }

    /// <summary>Adds a parent of <paramref name="childId"/>.</summary>
    /// <exception cref="ArgumentException">The person is invalid or cannot be placed where requested.</exception>
    public async Task<PersonRow> AddParentAsync(PersonRow input, long childId)
    {
        var (person, all) = await PrepareAsync(input);
        if (person.MotherId is not null || person.FatherId is not null || person.SpouseOfId is not null)
            throw new ArgumentException("A parent has no relations of its own yet.");
        // Only a person with no parents can get one, so nobody ever has more than a mother and a father.
        var child = all.FirstOrDefault(p => p.Id == childId);
        if (child == null || child.MotherId != null || child.FatherId != null)
            throw new ArgumentException("That person already has parents.");

        var added = await repository.AddAsync(person);
        await repository.UpdateAsync(WithParent(child, added));
        return added;
    }

    private async Task<(PersonRow Person, IReadOnlyList<PersonRow> All)> PrepareAsync(PersonRow input)
    {
        var person = input with { Id = 0, FirstName = input.FirstName.Trim(), LastName = input.LastName.Trim() };
        Validate(person.FirstName, person.LastName, person.Gender);
        return (person, await repository.GetAllAsync());
    }

    // The new person becomes the mother or the father of the row, by their own gender.
    private static PersonRow WithParent(PersonRow row, PersonRow parent) =>
        parent.Gender == Female ? row with { MotherId = parent.Id } : row with { FatherId = parent.Id };

    /// <exception cref="ArgumentException">No such person, or the details are invalid.</exception>
    public async Task<PersonRow> UpdateAsync(long id, string firstName, string lastName, Gender gender)
    {
        firstName = firstName.Trim();
        lastName = lastName.Trim();
        Validate(firstName, lastName, gender.ToString());
        var all = await repository.GetAllAsync();
        var existing = all.FirstOrDefault(p => p.Id == id);
        if (existing == null)
            throw new ArgumentException("No such person.");
        var value = gender.ToString();
        if (all.Any(p => (p.MotherId == id && value != Female) || (p.FatherId == id && value != Male)))
            throw new ArgumentException("A mother must be female and a father male.");
        return await repository.UpdateAsync(existing with { FirstName = firstName, LastName = lastName, Gender = value });
    }

    // A couple's children take the female partner as mother and the male one as father; a lone parent fills their own slot.
    private static (long? Mother, long? Father) Parents(PersonRow parent, PersonRow? spouse)
    {
        var couple = new List<PersonRow> { parent };
        if (spouse != null) couple.Add(spouse);
        var mother = couple.FirstOrDefault(p => p.Gender == Female);
        var father = couple.FirstOrDefault(p => p.Gender == Male);
        if (spouse is not null && (mother is null || father is null))
            throw new ArgumentException("Children need a mother and a father.");
        return (mother?.Id, father?.Id);
    }

    private static void Validate(string firstName, string lastName, string gender)
    {
        if (firstName.Length == 0 || firstName.Length > MaxNameLength || lastName.Length == 0 || lastName.Length > MaxNameLength)
            throw new ArgumentException("Name is empty or too long.");
        if (!Enum.GetNames<Gender>().Contains(gender))
            throw new ArgumentException("Unknown gender.");
    }
}
