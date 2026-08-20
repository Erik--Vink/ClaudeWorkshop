using IceBreaker.Api.Domain;

namespace IceBreaker.Api.Llm;

/// <summary>
/// Deterministic, no-network reply generator used whenever no Foundry API key is configured
/// (ADR-003). Ends the conversation on a Dutch goodbye keyword so E2E can exercise the
/// natural-end scenario without credentials.
/// </summary>
public class StubReplyGenerator : IReplyGenerator
{
    private static readonly string[] GoodbyeKeywords = ["dag", "doei", "tot ziens", "tot later"];

    public Task<GeneratedReply> GenerateAsync(
        Persona persona,
        IReadOnlyList<Message> history,
        string userMessage,
        CancellationToken cancellationToken = default)
    {
        var lowered = userMessage.ToLowerInvariant();
        var isGoodbye = GoodbyeKeywords.Any(lowered.Contains);

        var content = isGoodbye
            ? "Dag! Leuk gesproken, tot ziens!"
            : $"({persona.Name} knikt) Vertel eens meer daarover!";

        return Task.FromResult(new GeneratedReply(content, isGoodbye));
    }
}
