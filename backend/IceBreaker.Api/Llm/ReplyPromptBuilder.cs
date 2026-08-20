using IceBreaker.Api.Domain;

namespace IceBreaker.Api.Llm;

public record ConversationTurn(string Role, string Content);

/// <summary>Builds the Dutch conversation-reply prompt. Pure, no I/O.</summary>
public static class ReplyPromptBuilder
{
    public static string BuildSystemInstruction(Persona persona) => $$"""
        Je speelt de rol van {{persona.Name}} in een oefengesprek. Persoonlijkheid: {{persona.SystemPromptSeed}}
        Energieniveau: {{persona.EnergyLevel.ToString().ToLowerInvariant()}}. Stemming: {{persona.Mood}}.

        Reageer in het Nederlands, in karakter, met één korte conversationele beurt (1-3 zinnen) die past
        bij je energieniveau en stemming. Antwoord UITSLUITEND met één JSON-object, zonder uitleg of extra
        tekst, met exact deze velden:

        {
          "antwoord": string (je in-karakter reactie in het Nederlands),
          "beeindigt": boolean (true alleen als dit antwoord een natuurlijk afscheid/einde van het gesprek is)
        }
        """;

    /// <summary>Maps stored conversation history to alternating user/assistant turns for the LLM call.</summary>
    public static IReadOnlyList<ConversationTurn> MapHistory(IReadOnlyList<Message> history) =>
        history.Select(m => new ConversationTurn(
            m.Sender == MessageSender.User ? "user" : "assistant",
            m.Content)).ToList();
}
