using IceBreaker.Api.Domain;

namespace IceBreaker.Api.Llm;

/// <summary>Builds the Dutch persona-generation prompt. Pure, no I/O.</summary>
public static class PersonaPromptBuilder
{
    public static string Build(SocialContext context)
    {
        var ageRanges = string.Join(", ", Enum.GetNames<AgeRange>().Select(n => n.ToLowerInvariant()));
        var energyLevels = string.Join(", ", Enum.GetNames<EnergyLevel>().Select(n => n.ToLowerInvariant()));

        return $$"""
            Je verzint een realistisch fictief persoon om een gebruiker te helpen oefenen met social skills
            in de volgende sociale context: "{{context.Label}}" ({{context.Description}}).

            Bedenk een geloofwaardig persoon die je in deze context zou kunnen tegenkomen. Antwoord
            UITSLUITEND met één JSON-object, zonder uitleg of extra tekst, met exact deze velden:

            {
              "naam": string (een Nederlandse voornaam),
              "leeftijdscategorie": één van [{{ageRanges}}],
              "energieniveau": één van [{{energyLevels}}],
              "stemming": string (korte Nederlandse omschrijving van de stemming, bijv. "enthousiast"),
              "interesses": array van 2 tot 4 strings (korte Nederlandse interesses),
              "gedragsbeschrijving": string (1-2 zinnen in het Nederlands die beschrijven hoe deze
                persoon zich gedraagt in een gesprek, passend bij het energieniveau en de stemming)
            }
            """;
    }
}
