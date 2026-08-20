using IceBreaker.Api.Contracts;
using IceBreaker.Api.Domain;
using IceBreaker.Api.Repositories;

namespace IceBreaker.Api.Endpoints;

public static class SessionEndpoints
{
    public static void MapSessionEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/sessions");

        group.MapPost("/", async (
            CreateSessionRequest request,
            SocialContextCatalog catalog,
            ISessionRepository repository,
            CancellationToken cancellationToken) =>
        {
            if (!catalog.TryParseWireKey(request.ContextKey, out var contextKey) || !catalog.IsValidKey(request.ContextKey))
            {
                return Results.BadRequest(new ErrorResponse("CONTEXT_REQUIRED"));
            }

            var session = PracticeSession.CreateDraft(contextKey);
            await repository.CreateAsync(session, cancellationToken);

            var response = ToResponse(session);
            return Results.Created($"/api/sessions/{session.Id}", response);
        });

        group.MapGet("/{id:guid}", async (Guid id, ISessionRepository repository, CancellationToken cancellationToken) =>
        {
            var session = await repository.FindByIdAsync(id, cancellationToken);
            return session is null ? Results.NotFound() : Results.Ok(ToResponse(session));
        });
    }

    private static SessionResponse ToResponse(PracticeSession session) => new(
        session.Id,
        SocialContextCatalog.ToWireKey(session.Context),
        session.Status.ToString().ToLowerInvariant(),
        session.CreatedAt);
}
