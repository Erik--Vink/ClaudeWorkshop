using IceBreaker.Api.Domain;

namespace IceBreaker.Api.Llm;

public record GeneratedReply(string Content, bool EndsConversation);

public interface IReplyGenerator
{
    /// <summary>Generates a single in-character reply. Single attempt — retry is the caller's job.</summary>
    Task<GeneratedReply> GenerateAsync(
        Persona persona,
        IReadOnlyList<Message> history,
        string userMessage,
        CancellationToken cancellationToken = default);
}
