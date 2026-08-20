using IceBreaker.Api.Domain;

namespace IceBreaker.Api.Llm;

/// <summary>
/// Deterministic, no-network nudge evaluator used whenever no Foundry API key is configured.
/// Keeps dev/CI/E2E runnable and deterministic without credentials, mirroring
/// StubPersonaGenerator/StubReplyGenerator.
/// </summary>
public class StubNudgeEvaluator : INudgeEvaluator
{
    private static readonly string[] FlatPhrases =
    [
        "hoe gaat het",
        "hoe is het",
        "wat doe je",
        "alles goed",
    ];

    public Task<NudgeEvaluation?> EvaluateAsync(
        Persona persona,
        IReadOnlyList<Message> conversation,
        CancellationToken cancellationToken = default)
    {
        var userMessage = conversation[^2];
        var personaReply = conversation[^1];

        var triggerTypes = new HashSet<string>();

        var normalized = userMessage.Content.Trim().ToLowerInvariant().TrimEnd('?', '!', '.', ' ');
        if (FlatPhrases.Contains(normalized))
        {
            triggerTypes.Add(NudgeTriggerType.VlakkeVraag);
        }

        var replyWordCount = personaReply.Content.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
        if (replyWordCount <= 3)
        {
            triggerTypes.Add(NudgeTriggerType.VastgelopenGesprek);
        }

        if (triggerTypes.Count == 0)
        {
            return Task.FromResult<NudgeEvaluation?>(null);
        }

        var explanation = triggerTypes.Contains(NudgeTriggerType.VlakkeVraag)
            ? "Je vraag was vrij generiek en nodigt niet echt uit tot een dieper gesprek."
            : $"{persona.Name} reageert kort — het gesprek dreigt vast te lopen.";
        const string suggestion = "Probeer een open vraag te stellen die aansluit bij iets dat eerder gezegd is.";

        return Task.FromResult<NudgeEvaluation?>(new NudgeEvaluation(triggerTypes, explanation, suggestion));
    }
}
