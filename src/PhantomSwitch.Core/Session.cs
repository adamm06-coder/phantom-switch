using System.Text.Json.Serialization;

namespace PhantomSwitch.Core;

public enum Category { PERSON, ORGANIZATION, EMAIL, PHONE, ADDRESS, IDENTIFIER, NUMBER, DATE, CUSTOM }
public enum MatchMode { WholeValue, ExactSubstring }
public sealed record Alias(string Value, MatchMode Mode);

public sealed class Entity
{
    public string Token { get; init; } = "";
    public Category Category { get; init; }
    public string Canonical { get; internal set; } = "";
    internal List<Alias> AliasValues { get; init; } = [];
    public IReadOnlyList<Alias> Aliases => AliasValues.AsReadOnly();
    public bool Enabled { get; internal set; } = true;
    public bool Exported { get; internal set; }
    [JsonIgnore] public string Display => $"{Category}  ·  {Canonical}  ·  {Aliases.Count} spelling(s){(Enabled ? "" : " · paused")}{(Exported ? " · issued" : "")}";
}

// All edits pass through Session. Storage uses explicit snapshots, never UI state.
public sealed class Session
{
    public Guid Id { get; }
    public string Namespace => Id.ToString("N").ToUpperInvariant();
    public string Name { get; private set; }
    public int NextSequence { get; private set; } = 1;
    private readonly List<Entity> entities = [];
    public IReadOnlyList<Entity> Entities => entities.AsReadOnly();
    public bool Dirty { get; private set; }
    public bool IsSaved { get; internal set; }
    internal string? SavedFingerprint { get; set; }
    public Session(string name = "Untitled session") : this(Guid.NewGuid(), name) { }
    internal Session(Guid id, string name) { Id = id; Name = name; }
    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100) throw new InvalidOperationException("Use a session name of 1–100 characters.");
        if (Name != name.Trim()) { Name = name.Trim(); Dirty = true; }
    }
    public Entity Register(string value, Category category, MatchMode mode = MatchMode.WholeValue, Entity? aliasOf = null)
    {
        ValidateValue(value);
        if (!Enum.IsDefined(category) || !Enum.IsDefined(mode)) throw new InvalidOperationException("Choose a valid category and matching option.");
        if (aliasOf != null && !entities.Contains(aliasOf)) throw new InvalidOperationException("Choose an entity in this session.");
        var owner = entities.FirstOrDefault(e => e.Aliases.Any(a => a.Value == value));
        if (owner != null)
        {
            if (aliasOf != null && owner != aliasOf) throw new InvalidOperationException("That spelling already belongs to another entity. Similar names are never merged automatically.");
            if (owner.Aliases.First(a => a.Value == value).Mode != mode) throw new InvalidOperationException("That value is already registered with a different matching option.");
            if (!owner.Enabled) { owner.Enabled = true; Dirty = true; }
            return owner;
        }
        if (aliasOf == null)
        {
            aliasOf = new Entity { Token = $"[[PS_{Namespace}_{category}_{NextSequence++:D3}]]", Category = category, Canonical = value };
            entities.Add(aliasOf);
        }
        aliasOf.AliasValues.Add(new Alias(value, mode)); aliasOf.Enabled = true; Dirty = true;
        return aliasOf;
    }
    internal static void ValidateValue(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 10000) throw new InvalidOperationException("Enter a nonblank value up to 10,000 characters.");
        if (Engine.ReservedSpans(value).Count != 0) throw new InvalidOperationException("Phantom Switch placeholder syntax is reserved. Choose an original value without that syntax.");
    }
    public void SetCanonical(Entity entity, string value)
    {
        RequireEntity(entity); ValidateValue(value);
        if (entity.Exported && entity.Canonical != value) throw new InvalidOperationException("This placeholder has been copied. Its restoration value is locked; use a new entity or session for different meaning.");
        if (entity.Canonical != value) { entity.Canonical = value; Dirty = true; }
    }
    public void Toggle(Entity entity) { RequireEntity(entity); entity.Enabled = !entity.Enabled; Dirty = true; }
    public void MarkExported(IEnumerable<string> tokens)
    {
        foreach (var token in tokens.Distinct())
        {
            var entity = entities.Single(e => e.Token == token);
            if (!entity.Exported) { entity.Exported = true; Dirty = true; }
        }
    }
    private void RequireEntity(Entity entity) { if (!entities.Contains(entity)) throw new InvalidOperationException("Choose an entity in this session."); }
    internal void AcceptSaved(string fingerprint) { IsSaved = true; Dirty = false; SavedFingerprint = fingerprint; }
    internal static Session FromSnapshot(SessionSnapshot s)
    {
        if (s.Version != 1 || s.Id == Guid.Empty || string.IsNullOrWhiteSpace(s.Name) || s.Name.Length > 100 || s.Entities == null || s.Entities.Count > 10000)
            throw new InvalidDataException("Invalid session format.");
        var result = new Session(s.Id, s.Name);
        var aliases = new HashSet<string>(StringComparer.Ordinal);
        var tokens = new HashSet<string>(StringComparer.Ordinal);
        int max = 0;
        foreach (var e in s.Entities)
        {
            ValidateValue(e.Canonical);
            var m = Engine.ExactToken.Match(e.Token);
            if (!m.Success || m.Value != e.Token || m.Groups[1].Value != result.Namespace || m.Groups[2].Value != e.Category.ToString() || !Enum.IsDefined(e.Category) || !tokens.Add(e.Token) || e.Aliases == null || e.Aliases.Count == 0)
                throw new InvalidDataException("Invalid mapping.");
            max = Math.Max(max, int.Parse(m.Groups[3].Value));
            foreach (var a in e.Aliases) { ValidateValue(a.Value); if (!Enum.IsDefined(a.Mode) || !aliases.Add(a.Value)) throw new InvalidDataException("Conflicting aliases."); }
            // Conservatively lock every mapping reopened from disk. An older saved copy may predate export.
            result.entities.Add(new Entity { Token = e.Token, Category = e.Category, Canonical = e.Canonical, AliasValues = [.. e.Aliases], Enabled = e.Enabled, Exported = true });
        }
        if (s.NextSequence <= max || s.NextSequence < 1) throw new InvalidDataException("Invalid sequence.");
        result.NextSequence = s.NextSequence;
        return result;
    }
}

public sealed record EntitySnapshot(string Token, Category Category, string Canonical, List<Alias> Aliases, bool Enabled);
public sealed record SessionSnapshot(int Version, Guid Id, string Name, int NextSequence, List<EntitySnapshot> Entities)
{
    public static SessionSnapshot From(Session s) => new(1, s.Id, s.Name, s.NextSequence,
        s.Entities.Select(e => new EntitySnapshot(e.Token, e.Category, e.Canonical, [.. e.Aliases], e.Enabled)).ToList());
}
