using System.Numerics;
using Dalamud.Configuration;

namespace RetainerRecall;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public string? Language { get; set; }
    public bool InitializeLanguage(Func<string?> game, Func<string?> dalamud)
    {
        var resolved = L.Resolve(Language, game, dalamud);
        var changed = Language != resolved;
        Language = resolved;
        L.Set(resolved);
        return changed;
    }
    public ButtonSettings Player = new();
    public ButtonSettings Retainer = new() { Offset = new(8, 42) };
    public bool EnableListing = true;
    public ListingKey ListingKey = ListingKey.RightAlt;
    public float ListingDelaySeconds = 1.5f;
    public bool UseMarketbuddyLimit = true;
    public int ListingStackLimit = 99;
    public bool EnablePatrolListing;
    [Newtonsoft.Json.JsonProperty(ObjectCreationHandling = Newtonsoft.Json.ObjectCreationHandling.Replace)]
    public List<PatrolList> PatrolLists = [new() { Name = "List 1", Enabled = true }];

    private uint[]? patrolTargets;
    [Newtonsoft.Json.JsonIgnore]
    public IReadOnlyCollection<uint> PatrolItemIds => patrolTargets ??= PatrolLists
        .Where(list => list.Enabled).SelectMany(list => list.Items).Distinct().ToArray();
    public void InvalidatePatrolTargets() => patrolTargets = null;

    public bool CanName(string name, PatrolList? except = null) =>
        name.Length is > 0 and <= 48 && name == name.Trim() && !name.Contains("##") && !name.Any(char.IsControl) &&
        !PatrolLists.Any(list => list != except && string.Equals(name, list.Name, StringComparison.OrdinalIgnoreCase));
}

public sealed class PatrolList
{
    public string Name = "";
    public bool Enabled;
    public List<uint> Items = [];
}

public enum ListingKey { RightAlt, LeftAlt, RightControl, LeftControl, RightShift, LeftShift }

[Serializable]
public sealed class ButtonSettings
{
    public bool Visible = true;
    public float DelaySeconds = 1.5f;
    public Vector2 Offset = new(8, 8);
}
