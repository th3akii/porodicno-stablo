using Chetah;
using Chetah.Generated;
using Chetah.Sqlite;

namespace PorodicnoStablo.Services;

public sealed class SqlitePersonRepository : IPersonRepository
{
    private readonly SqliteDb db;

    // Writes are read-modify-write in the service, so they are serialized.
    private readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1);

    public SqlitePersonRepository(SqliteDb db)
    {
        this.db = db;
    }

    public async Task<IReadOnlyList<PersonRow>> GetAllAsync() => await db.Select<PersonRow>().OrderBy(r => r.Id).ToListAsync();

    public async Task<PersonRow> AddAsync(PersonRow person)
    {
        await gate.WaitAsync();
        try
        {
            return await db.Insert<PersonRow>()
                .Values(new { person.FirstName, person.LastName, person.Gender, person.MotherId, person.FatherId, person.SpouseOfId })
                .ReturningAll()
                .SingleAsync();
        }
        finally { gate.Release(); }
    }

    public async Task<PersonRow> UpdateAsync(PersonRow person)
    {
        await gate.WaitAsync();
        try
        {
            var id = person.Id;
            return await db.Update<PersonRow>()
                .Set(r => r.FirstName, person.FirstName)
                .Set(r => r.LastName, person.LastName)
                .Set(r => r.Gender, person.Gender)
                .Set(r => r.MotherId, person.MotherId)
                .Set(r => r.FatherId, person.FatherId)
                .Set(r => r.SpouseOfId, person.SpouseOfId)
                .Where(r => r.Id == id)
                .ReturningAll()
                .SingleAsync();
        }
        finally { gate.Release(); }
    }

    public async Task RemoveAsync(long id, IReadOnlyList<PersonRow> updated)
    {
        await gate.WaitAsync();
        try
        {
            await using var tx = await db.BeginTransactionAsync();
            // Relinking first frees every reference to the removed row, so the delete cannot hit a foreign key.
            await SaveAsync(tx, updated);
            await tx.Delete<PersonRow>().Where(r => r.Id == id).ExecuteAsync();
            await tx.CommitAsync();
        }
        finally { gate.Release(); }
    }

    private static async Task SaveAsync(ChetahTransaction tx, IReadOnlyList<PersonRow> rows)
    {
        foreach (var row in rows)
        {
            var id = row.Id;
            await tx.Update<PersonRow>()
                .Set(r => r.FirstName, row.FirstName)
                .Set(r => r.LastName, row.LastName)
                .Set(r => r.Gender, row.Gender)
                .Set(r => r.MotherId, row.MotherId)
                .Set(r => r.FatherId, row.FatherId)
                .Set(r => r.SpouseOfId, row.SpouseOfId)
                .Where(r => r.Id == id)
                .ExecuteAsync();
        }
    }
}
