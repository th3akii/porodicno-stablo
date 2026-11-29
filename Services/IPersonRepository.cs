using Chetah.Generated;

namespace PorodicnoStablo.Services;

public interface IPersonRepository
{
    Task<IReadOnlyList<PersonRow>> GetAllAsync();

    /// <summary>Persists the person; its Id is ignored and assigned.</summary>
    Task<PersonRow> AddAsync(PersonRow person);

    /// <summary>Replaces the stored person that has the same Id.</summary>
    Task<PersonRow> UpdateAsync(PersonRow person);

    /// <summary>Saves the relatives, then deletes the person, in one write.</summary>
    Task RemoveAsync(long id, IReadOnlyList<PersonRow> updated);
}
