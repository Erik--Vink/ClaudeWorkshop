using IceBreaker.Api.Domain;

namespace IceBreaker.Api.Llm;

/// <summary>Builds the Dutch coaching-evaluation prompt. Pure, no I/O.</summary>
public static class NudgePromptBuilder
{
    public static string BuildSystemInstruction(Persona persona) => $$"""
        Je bent een Nederlandse gesprekscoach die meekijkt met een oefengesprek tussen een gebruiker
        en een AI-persona ({{persona.Name}}). Je doet NIET zelf mee aan het gesprek. Je taak is om
        het LAATSTE bericht van de gebruiker te beoordelen op twee mogelijke problemen:

        1. "vastgelopen_gesprek": is de reactie van {{persona.Name}} op dit bericht kort, afstandelijk
           of ongeïnteresseerd — een teken dat het gesprek vastloopt door dit bericht?
        2. "vlakke_vraag": was het bericht van de gebruiker een gesloten, generieke of vlakke vraag
           (bijv. "Hoe gaat het?") in plaats van een open, betrokken vraag die het gesprek vooruit helpt?

        Antwoord UITSLUITEND met één JSON-object, zonder uitleg of extra tekst, met exact deze velden:

        {
          "vastgelopen_gesprek": boolean,
          "vlakke_vraag": boolean,
          "uitleg": string (leeg als beide false; anders een korte Nederlandse uitleg van wat er misging),
          "advies": string (leeg als beide false; anders een concreet Nederlands advies om het beter te doen)
        }
        """;

    public const string FinalInstructionTurn =
        "Beoordeel nu het laatste bericht van de gebruiker volgens de systeeminstructies en antwoord met het JSON-object.";
}
