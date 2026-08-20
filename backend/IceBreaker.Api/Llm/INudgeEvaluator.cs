using IceBreaker.Api.Domain;

namespace IceBreaker.Api.Llm;

public record NudgeEvaluation(ISet<string> TriggerTypes, string Explanation, string Suggestion);

public interface INudgeEvaluator
{
    /// <summary>
    /// Evaluates the last user message (the second-to-last entry in <paramref name="conversation"/>,
    /// followed by the persona's just-generated reply as the last entry) for stall/flat-question
    /// triggers. Returns null when neither trigger fires (spec 009 §5.4 — no-trigger evaluations
    /// leave no trace). Single attempt, no retry — failures are the caller's responsibility to
    /// swallow silently (spec 009 NFR-001).
    /// </summary>
    Task<NudgeEvaluation?> EvaluateAsync(
        Persona persona,
        IReadOnlyList<Message> conversation,
        CancellationToken cancellationToken = default);
}
