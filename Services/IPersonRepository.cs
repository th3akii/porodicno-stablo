using PorodicnoStablo.Models;

namespace PorodicnoStablo.Services;

// Storage seam: swap JsonPersonRepository for a SQLite/EF implementation in Program.cs when the database exists.
public interface IPersonRepository
{
    Task<IReadOnlyList<Person>> GetAllAsync();

    /// <summary>Persists the person and assigns its Id.</summary>
    Task<Person> AddAsync(NewPerson person);

    /// <summary>Replaces the stored person that has the same Id.</summary>
    Task UpdateAsync(Person person);

    /// <summary>Deletes the person and saves the relinked relatives in the same write.</summary>
    Task RemoveAsync(int id, IReadOnlyList<Person> updated);
}
