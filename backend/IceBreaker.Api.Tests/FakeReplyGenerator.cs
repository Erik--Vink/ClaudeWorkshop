using IceBreaker.Api.Domain;
using IceBreaker.Api.Llm;

namespace IceBreaker.Api.Tests;

/// <summary>Configurable test double for <see cref="IReplyGenerator"/> — never calls the real Foundry client.</summary>
public class FakeReplyGenerator : IReplyGenerator
{
    private int _calls;

    public int FailuresBeforeSuccess { get; set; }
    public bool AlwaysFails { get; set; }
    public bool EndsConversation { get; set; }
    public string ReplyContent { get; set; } = "Leuk je te ontmoeten!";
    public int CallCount => _calls;

    public Task<GeneratedReply> GenerateAsync(
        Persona persona,
        IReadOnlyList<Message> history,
        string userMessage,
        CancellationToken cancellationToken = default)
    {
        _calls++;

        if (AlwaysFails || _calls <= FailuresBeforeSuccess)
        {
            throw new InvalidOperationException("Simulated reply generation failure.");
        }

        return Task.FromResult(new GeneratedReply(ReplyContent, EndsConversation));
    }
}
