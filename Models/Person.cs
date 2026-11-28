using System.Text.Json.Serialization;

namespace PorodicnoStablo.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum Gender { Male, Female }

// A person is either a blood relative (ParentId; null only for the tree root) or a spouse (SpouseOfId), never both.
public record Person(int Id, string FirstName, string LastName, Gender Gender, int? ParentId, int? SpouseOfId);

public record NewPerson(string FirstName, string LastName, Gender Gender, int? ParentId, int? SpouseOfId);
