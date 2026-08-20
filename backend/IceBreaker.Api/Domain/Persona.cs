namespace IceBreaker.Api.Domain;

public enum AgeRange
{
    Twintiger,
    Dertiger,
    Veertiger,
    Vijftiger,
    Zestigplus,
}

public enum EnergyLevel
{
    Laag,
    Gemiddeld,
    Hoog,
}

public class PersonaValidationException(string message) : Exception(message);

public record TraitUnit(string Unit, string Value);

/// <summary>
/// EF Core-mapped entity. A persona is generated once per session (spec 002 §5.4)
/// and stays internally consistent for its lifetime; only the reveal state changes.
/// </summary>
public class Persona
{
    public const string NameUnit = "name";
    public const string AgeRangeUnit = "age_range";
    public const string EnergyLevelUnit = "energy_level";
    public const string MoodUnit = "mood";
    public const string InterestUnitPrefix = "interest:";

    public Guid Id { get; private set; }
    public Guid SessionId { get; private set; }
    public string Name { get; private set; } = null!;
    public AgeRange AgeRange { get; private set; }
    public EnergyLevel EnergyLevel { get; private set; }
    public string Mood { get; private set; } = null!;
    public IReadOnlyList<string> Interests { get; private set; } = [];
    public ISet<string> RevealedTraits { get; private set; } = new HashSet<string>();

    /// <summary>Short Dutch description of this persona, consumed by spec 005's conversation prompt.</summary>
    public string SystemPromptSeed { get; private set; } = null!;

    // EF Core requires a parameterless constructor for materialization.
    private Persona()
    {
    }

    public static Persona Create(
        Guid sessionId,
        string name,
        AgeRange ageRange,
        EnergyLevel energyLevel,
        string mood,
        IReadOnlyList<string> interests,
        string systemPromptSeed)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new PersonaValidationException("Persona name must not be empty.");
        }

        if (string.IsNullOrWhiteSpace(mood))
        {
            throw new PersonaValidationException("Persona mood must not be empty.");
        }

        if (interests.Count is < 2 or > 4)
        {
            throw new PersonaValidationException(
                $"Persona must have between 2 and 4 interests, got {interests.Count}.");
        }

        return new Persona
        {
            Id = Guid.NewGuid(),
            SessionId = sessionId,
            Name = name,
            AgeRange = ageRange,
            EnergyLevel = energyLevel,
            Mood = mood,
            Interests = interests,
            SystemPromptSeed = systemPromptSeed,
            RevealedTraits = new HashSet<string>(),
        };
    }

    /// <summary>Canonical reveal order: name → age range → energy level → mood → each interest.</summary>
    public IReadOnlyList<TraitUnit> AllUnits()
    {
        var units = new List<TraitUnit>
        {
            new(NameUnit, Name),
            new(AgeRangeUnit, AgeRange.ToString().ToLowerInvariant()),
            new(EnergyLevelUnit, EnergyLevel.ToString().ToLowerInvariant()),
            new(MoodUnit, Mood),
        };

        for (var i = 0; i < Interests.Count; i++)
        {
            units.Add(new TraitUnit($"{InterestUnitPrefix}{i}", Interests[i]));
        }

        return units;
    }

    public bool IsFullyRevealed => RevealedTraits.Count >= AllUnits().Count;

    public void RevealAll()
    {
        foreach (var unit in AllUnits())
        {
            RevealedTraits.Add(unit.Unit);
        }
    }

    /// <summary>Reveals the next still-hidden unit in canonical order, or returns null if none remain.</summary>
    public TraitUnit? 
    
    RevealOne()
    {
        foreach (var unit in AllUnits())
        {
            if (RevealedTraits.Add(unit.Unit))
            {
                return unit;
            }
        }

        return null;
    }

    public IReadOnlyList<TraitUnit> RevealedUnits() =>
        AllUnits().Where(u => RevealedTraits.Contains(u.Unit)).ToList();
}
