using IceBreaker.Api.Domain;
using IceBreaker.Api.Llm;

namespace IceBreaker.Api.Tests;

/// <summary>Configurable test double for <see cref="INudgeEvaluator"/> — never calls the real Foundry client.</summary>
public class FakeNudgeEvaluator : INudgeEvaluator
{
    public NudgeEvaluation? Result { get; set; }
    public bool AlwaysThrows { get; set; }
    public int CallCount { get; private set; }

    public Task<NudgeEvaluation?> EvaluateAsync(
        Persona persona,
        IReadOnlyList<Message> conversation,
        CancellationToken cancellationToken = default)
    {
        CallCount++;

        if (AlwaysThrows)
        {
            throw new InvalidOperationException("Simulated nudge evaluation failure.");
        }

        return Task.FromResult(Result);
    }
}
