using System.Text.Json;
using PorodicnoStablo.Models;

namespace PorodicnoStablo.Services;

public sealed class JsonPersonRepository(IWebHostEnvironment env) : IPersonRepository
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    // Placeholder family used until the real data is entered; written to the file on first run.
    private static readonly Person[] Seed =
    [
        new(1, "Osoba 1", "Prezime", Gender.Male, null, null),
        new(2, "Osoba 2", "Prezime", Gender.Female, null, 1),
        new(3, "Osoba 3", "Prezime", Gender.Male, 1, null),
        new(4, "Osoba 4", "Prezime", Gender.Female, null, 3),
        new(5, "Osoba 5", "Prezime", Gender.Male, 3, null),
        new(6, "Osoba 6", "Prezime", Gender.Female, null, 5),
        new(7, "Osoba 7", "Prezime", Gender.Female, 5, null),
        new(8, "Osoba 8", "Prezime", Gender.Male, 5, null),
        new(9, "Osoba 9", "Prezime", Gender.Female, 3, null),
        new(10, "Osoba 10", "Prezime", Gender.Female, 1, null),
        new(11, "Osoba 11", "Prezime", Gender.Male, null, 10),
        new(12, "Osoba 12", "Prezime", Gender.Female, 10, null),
        new(13, "Osoba 13", "Prezime", Gender.Male, 12, null),
    ];

    private readonly string directory = Path.Combine(env.ContentRootPath, "App_Data");
    private string FilePath => Path.Combine(directory, "people.json");
    private readonly SemaphoreSlim gate = new(1, 1);
    private List<Person>? people;

    public async Task<IReadOnlyList<Person>> GetAllAsync()
    {
        await gate.WaitAsync();
        try { return [.. await LoadAsync()]; }
        finally { gate.Release(); }
    }

    public async Task<Person> AddAsync(NewPerson input)
    {
        await gate.WaitAsync();
        try
        {
            var all = await LoadAsync();
            var person = new Person(all.Count == 0 ? 1 : all.Max(p => p.Id) + 1,
                input.FirstName, input.LastName, input.Gender, input.ParentId, input.SpouseOfId);
            // The new parent and the child's ParentId change in one write, so the file never holds half a link.
            List<Person> next = [.. all.Select(p => p.Id == input.ParentOfId ? p with { ParentId = person.Id } : p), person];
            await SaveAsync(next);
            people = next; // only after the file write succeeded, so memory never runs ahead of disk
            return person;
        }
        finally { gate.Release(); }
    }

    public async Task UpdateAsync(Person person)
    {
        await gate.WaitAsync();
        try
        {
            List<Person> next = [.. (await LoadAsync()).Select(p => p.Id == person.Id ? person : p)];
            await SaveAsync(next);
            people = next;
        }
        finally { gate.Release(); }
    }

    public async Task RemoveAsync(int id, IReadOnlyList<Person> updated)
    {
        await gate.WaitAsync();
        try
        {
            var changed = updated.ToDictionary(p => p.Id);
            List<Person> next = [.. (await LoadAsync()).Where(p => p.Id != id).Select(p => changed.GetValueOrDefault(p.Id, p))];
            await SaveAsync(next);
            people = next;
        }
        finally { gate.Release(); }
    }

    private async Task<List<Person>> LoadAsync()
    {
        if (people is not null) return people;
        if (File.Exists(FilePath))
        {
            people = JsonSerializer.Deserialize<List<Person>>(await File.ReadAllTextAsync(FilePath), Json) ?? [];
            return people;
        }
        people = [.. Seed];
        await SaveAsync(people);
        return people;
    }

    private async Task SaveAsync(List<Person> all)
    {
        Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(FilePath, JsonSerializer.Serialize(all, Json));
    }
}
