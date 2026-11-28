using System.Text.Json.Serialization;

namespace PorodicnoStablo.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum Gender { Male, Female }

// A person is either a primary (SpouseOfId null; ParentId is null only at the top of a line) or a spouse
// (SpouseOfId set). Spouses may have their own ParentId: their family hangs off the side of the couple.
// A person has at most two parents: the ParentId person plus that person's spouse.
public record Person(int Id, string FirstName, string LastName, Gender Gender, int? ParentId, int? SpouseOfId);

// Exactly one of ParentId / SpouseOfId / ParentOfId is set (none for the very first person).
// ParentOfId makes the new person the parent of that existing person.
public record NewPerson(string FirstName, string LastName, Gender Gender, int? ParentId, int? SpouseOfId, int? ParentOfId = null);
