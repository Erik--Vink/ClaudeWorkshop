namespace IceBreaker.Api.Domain;

public class NudgeValidationException(string message) : Exception(message);

public static class NudgeTriggerType
{
    public const string VastgelopenGesprek = "vastgelopen_gesprek";
    public const string VlakkeVraag = "vlakke_vraag";
}

/// <summary>
/// EF Core-mapped entity. A coaching nudge attached to the user Message that triggered it
/// (spec 009 §5.1) — never attached to a persona message, and never alters the reply it
/// accompanies (FR-005).
/// </summary>
public class Nudge
{
    public Guid Id { get; private set; }
    public Guid MessageId { get; private set; }
    public ISet<string> TriggerTypes { get; private set; } = new HashSet<string>();
    public string Explanation { get; private set; } = null!;
    public string Suggestion { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }

    // EF Core requires a parameterless constructor for materialization.
    private Nudge()
    {
    }

    public static Nudge Create(Guid messageId, ISet<string> triggerTypes, string explanation, string suggestion)
    {
        if (triggerTypes.Count == 0)
        {
            throw new NudgeValidationException("A Nudge must have at least one trigger type.");
        }

        if (string.IsNullOrWhiteSpace(explanation))
        {
            throw new NudgeValidationException("Nudge explanation must not be empty.");
        }

        if (string.IsNullOrWhiteSpace(suggestion))
        {
            throw new NudgeValidationException("Nudge suggestion must not be empty.");
        }

        return new Nudge
        {
            Id = Guid.NewGuid(),
            MessageId = messageId,
            TriggerTypes = triggerTypes,
            Explanation = explanation,
            Suggestion = suggestion,
            CreatedAt = DateTimeOffset.UtcNow,
        };
    }
}
