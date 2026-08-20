namespace IceBreaker.Api.Domain;

/// <summary>
/// Single source of truth for the fixed, closed set of social contexts (spec 001 §5.4).
/// Not a database table by design — see FEAT-001 plan decision 2.
/// </summary>
public class SocialContextCatalog
{
    private static readonly IReadOnlyList<SocialContext> All =
    [
        new(SocialContextKey.Werkvergadering, "Werkvergadering",
            "Een zakelijke setting met collega's — beleefd, doelgericht, gemiddelde energie.", IsActive: true),
        new(SocialContextKey.Feestje, "Feestje",
            "Feestje — casual, veel energie, kletsen met onbekenden.", IsActive: true),
        new(SocialContextKey.Netwerkevent, "Netwerkevent",
            "Professioneel netwerken — nieuwe contacten leggen in een korte tijd.", IsActive: true),
        new(SocialContextKey.EersteWerkdag, "Eerste werkdag",
            "Je eerste dag bij een nieuwe baan — nieuwe collega's, onwennig en spannend.", IsActive: true),
    ];

    private static readonly IReadOnlyDictionary<SocialContextKey, string> WireKeys = new Dictionary<SocialContextKey, string>
    {
        [SocialContextKey.Werkvergadering] = "werkvergadering",
        [SocialContextKey.Feestje] = "feestje",
        [SocialContextKey.Netwerkevent] = "netwerkevent",
        [SocialContextKey.EersteWerkdag] = "eerste_werkdag",
    };

    public IReadOnlyList<SocialContext> GetActive() => All.Where(c => c.IsActive).ToList();

    public static string ToWireKey(SocialContextKey key) => WireKeys[key];

    public static SocialContextKey FromWireKey(string wireKey) =>
        WireKeys.Single(pair => pair.Value == wireKey).Key;

    public bool TryParseWireKey(string? wireKey, out SocialContextKey key)
    {
        foreach (var (candidateKey, candidateWireKey) in WireKeys)
        {
            if (string.Equals(candidateWireKey, wireKey, StringComparison.Ordinal))
            {
                key = candidateKey;
                return true;
            }
        }

        key = default;
        return false;
    }

    public bool IsValidKey(string? wireKey) =>
        TryParseWireKey(wireKey, out var key) && All.Single(c => c.Key == key).IsActive;
}
