namespace IceBreaker.Api.Domain;

public enum SocialContextKey
{
    Werkvergadering,
    Feestje,
    Netwerkevent,
    EersteWerkdag,
}

public record SocialContext(SocialContextKey Key, string Label, string Description, bool IsActive);
