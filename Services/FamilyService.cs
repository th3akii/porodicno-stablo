using PorodicnoStablo.Models;

namespace PorodicnoStablo.Services;

// Tree rules live here, not in the repository, so they survive the move to a database.
public sealed class FamilyService(IPersonRepository repository)
{
    private const int MaxNameLength = 40;

    public Task<IReadOnlyList<Person>> GetAllAsync() => repository.GetAllAsync();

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

        // The first person has no relation; everyone after is exactly a child or a spouse.
        if (all.Count == 0 ? hasParent || hasSpouse : hasParent == hasSpouse)
            throw new ArgumentException("A person must be a child or a spouse of an existing person.");

        if (hasParent && all.FirstOrDefault(p => p.Id == person.ParentId) is not { SpouseOfId: null })
            throw new ArgumentException("Children attach to the blood relative of a couple.");

        if (hasSpouse && (all.FirstOrDefault(p => p.Id == person.SpouseOfId) is not { SpouseOfId: null }
                          || all.Any(p => p.SpouseOfId == person.SpouseOfId)))
            throw new ArgumentException("That person already has a spouse.");

        return await repository.AddAsync(person);
    }
}
