using Chetah.Generated;
using Chetah.Sqlite;

namespace PorodicnoStablo.Services;

public sealed class FamilyQueries(SqliteDb db)
{
    public async Task<PersonRow?> MotherAsync(long id) =>
        await db.Select<PersonRow>()
            .InnerJoin<PersonRow>((child, mother) => child.MotherId == mother.Id)
            .Where(j => j.Left.Id == id)
            .Select(j => j.Right)
            .FirstOrDefaultAsync();

    public async Task<PersonRow?> FatherAsync(long id) =>
        await db.Select<PersonRow>()
            .InnerJoin<PersonRow>((child, father) => child.FatherId == father.Id)
            .Where(j => j.Left.Id == id)
            .Select(j => j.Right)
            .FirstOrDefaultAsync();

    public async Task<IReadOnlyList<PersonRow>> ParentsAsync(long id) =>
        await db.Select<PersonRow>()
            .InnerJoin<PersonRow>((child, parent) => parent.Id == child.MotherId || parent.Id == child.FatherId)
            .Where(j => j.Left.Id == id)
            .Select(j => j.Right)
            .OrderBy(p => p.Id)
            .ToListAsync();

    public async Task<IReadOnlyList<PersonRow>> ChildrenAsync(long id) =>
        await db.Select<PersonRow>()
            .Where(p => p.MotherId == id || p.FatherId == id)
            .OrderBy(p => p.Id)
            .ToListAsync();

    public async Task<IReadOnlyList<PersonRow>> GrandmothersAsync(long id)
    {
        var grandmothers = new List<PersonRow>();

        var mothersMother = await MotherGrandmotherAsync(id);
        if (mothersMother is not null) grandmothers.Add(mothersMother);

        var fathersMother = await FatherGrandmotherAsync(id);
        if (fathersMother is not null) grandmothers.Add(fathersMother);

        return grandmothers;
    }
    
    public async Task<PersonRow?> MotherGrandmotherAsync(long id)
    {
        var mother = await MotherAsync(id);
        if (mother is null) return null;
        return await MotherAsync(mother.Id);
    }

    public async Task<PersonRow?> FatherGrandmotherAsync(long id)
    {
        var father = await FatherAsync(id);
        if (father is null) return null;
        return await MotherAsync(father.Id);
    }
    
    public async Task<IReadOnlyList<PersonRow>> MaternalGrandmothersChildrenAsync(long id)
    {
        var grandmother = await MotherGrandmotherAsync(id);
        if (grandmother is null) return [];
        return await ChildrenAsync(grandmother.Id);
    }

    public async Task<IReadOnlyList<PersonRow>> FatherGrandmothersChildrenAsync(long id)
    {
        var grandmother = await FatherGrandmotherAsync(id);
        if (grandmother is null) return [];
        return await ChildrenAsync(grandmother.Id);
    }

    public async Task<IReadOnlyList<PersonRow>> MothersSiblingsAsync(long id)
    {
        var mother = await MotherAsync(id);
        if (mother is null) return [];
        return await SiblingsAsync(mother);
    }

    public async Task<IReadOnlyList<PersonRow>> FathersSiblingsAsync(long id)
    {
        var father = await FatherAsync(id);
        if (father is null) return [];
        return await SiblingsAsync(father);
    }

    private async Task<IReadOnlyList<PersonRow>> SiblingsAsync(PersonRow person)
    {
        var (id, motherId, fatherId) = (person.Id, person.MotherId, person.FatherId);
        return await db.Select<PersonRow>()
            .Where(s => s.Id != id && ((motherId != null && s.MotherId == motherId) || (fatherId != null && s.FatherId == fatherId)))
            .OrderBy(s => s.Id)
            .ToListAsync();
    }
}
