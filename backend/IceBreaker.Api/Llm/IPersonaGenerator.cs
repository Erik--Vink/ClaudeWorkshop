using IceBreaker.Api.Domain;

namespace IceBreaker.Api.Llm;

public interface IPersonaGenerator
{
    /// <summary>Generates a single persona for the given session/context. Single attempt — retry is the caller's job.</summary>
    Task<Persona> GenerateAsync(Guid sessionId, SocialContextKey context, CancellationToken cancellationToken = default);
}
