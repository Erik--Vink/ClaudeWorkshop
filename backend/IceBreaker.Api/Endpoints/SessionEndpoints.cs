using IceBreaker.Api.Contracts;
using IceBreaker.Api.Domain;
using IceBreaker.Api.Llm;
using IceBreaker.Api.Repositories;
using Microsoft.Extensions.Options;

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

        group.MapPost("/{id:guid}/start", async (
            Guid id,
            ISessionRepository repository,
            IPersonaGenerator generator,
            IOptions<FoundryOptions> foundryOptions,
            CancellationToken cancellationToken) =>
        {
            var session = await repository.FindByIdAsync(id, cancellationToken);
            if (session is null)
            {
                return Results.NotFound();
            }

            // Idempotent: a persona is generated once per session (spec 002 §5.4).
            if (session.Persona is not null)
            {
                return Results.Ok(ToResponse(session));
            }

            try
            {
                var persona = await LlmRetry.ExecuteAsync(
                    ct => generator.GenerateAsync(session.Id, session.Context, ct),
                    foundryOptions.Value.MaxGenerationAttempts,
                    cancellationToken);

                session.AttachPersona(persona);
                await repository.UpdateAsync(session, cancellationToken);

                return Results.Ok(ToResponse(session));
            }
            catch (Exception)
            {
                return Results.Json(
                    new ErrorResponse("PERSONA_GENERATION_FAILED"),
                    statusCode: StatusCodes.Status502BadGateway);
            }
        });

        group.MapPost("/{id:guid}/hints", async (
            Guid id,
            HintRequest request,
            ISessionRepository repository,
            CancellationToken cancellationToken) =>
        {
            var session = await repository.FindByIdAsync(id, cancellationToken);
            if (session is null)
            {
                return Results.NotFound();
            }

            if (session.Persona is null)
            {
                return Results.Json(
                    new ErrorResponse("SESSION_NOT_STARTED"),
                    statusCode: StatusCodes.Status409Conflict);
            }

            if (request.Mode is not ("all" or "one"))
            {
                return Results.BadRequest(new ErrorResponse("HINT_MODE_REQUIRED"));
            }

            var persona = session.Persona;
            var alreadyRevealedUnits = new HashSet<string>(persona.RevealedTraits);

            if (request.Mode == "all")
            {
                persona.RevealAll();
            }
            else
            {
                persona.RevealOne();
            }

            await repository.UpdateAsync(session, cancellationToken);

            var revealed = ToRevealedTraitDtos(persona.RevealedUnits());
            var newlyRevealed = ToRevealedTraitDtos(
                persona.RevealedUnits().Where(u => !alreadyRevealedUnits.Contains(u.Unit)));
            var remainingHiddenCount = persona.AllUnits().Count - persona.RevealedTraits.Count;

            return Results.Ok(new HintResponse(revealed, newlyRevealed, remainingHiddenCount, remainingHiddenCount == 0 && newlyRevealed.Count == 0));
        });

        group.MapPost("/{id:guid}/messages", async (
            Guid id,
            SendMessageRequest request,
            ISessionRepository repository,
            IReplyGenerator generator,
            INudgeEvaluator nudgeEvaluator,
            IOptions<FoundryOptions> foundryOptions,
            CancellationToken cancellationToken) =>
        {
            var session = await repository.FindByIdAsync(id, cancellationToken);
            if (session is null)
            {
                return Results.NotFound();
            }

            if (string.IsNullOrWhiteSpace(request.Content))
            {
                return Results.BadRequest(new ErrorResponse("MESSAGE_REQUIRED"));
            }

            if (session.Status != SessionStatus.Active)
            {
                return Results.Json(
                    new ErrorResponse("SESSION_NOT_ACTIVE"),
                    statusCode: StatusCodes.Status409Conflict);
            }

            var userMessage = session.AddUserMessage(request.Content);

            try
            {
                var reply = await LlmRetry.ExecuteAsync(
                    ct => generator.GenerateAsync(session.Persona!, session.Messages, request.Content, ct),
                    foundryOptions.Value.MaxGenerationAttempts,
                    cancellationToken);

                session.AddPersonaMessage(reply.Content);
                if (reply.EndsConversation)
                {
                    session.EndByPersona();
                }

                // Spec 009 NFR-001: nudge evaluation fails silently, never retried, and must
                // never block or delay the persona's reply above — it only runs after that
                // reply already succeeded, and any failure here is swallowed without affecting it.
                try
                {
                    var nudgeEvaluation = await nudgeEvaluator.EvaluateAsync(session.Persona!, session.Messages, cancellationToken);
                    if (nudgeEvaluation is not null)
                    {
                        session.AttachNudgeToMessage(
                            userMessage.Id, nudgeEvaluation.TriggerTypes, nudgeEvaluation.Explanation, nudgeEvaluation.Suggestion);
                    }
                }
                catch (Exception)
                {
                    // Intentionally swallowed — no retry, no error surfaced (spec 009 EC-1).
                }

                await repository.UpdateAsync(session, cancellationToken);

                return Results.Ok(ToResponse(session));
            }
            catch (Exception)
            {
                // Nothing is persisted: the in-memory user message is discarded with the
                // request scope since UpdateAsync (SaveChanges) is never called (spec 005 EC-2).
                return Results.Json(
                    new ErrorResponse("REPLY_GENERATION_FAILED"),
                    statusCode: StatusCodes.Status502BadGateway);
            }
        });

        group.MapPost("/{id:guid}/end", async (
            Guid id,
            ISessionRepository repository,
            CancellationToken cancellationToken) =>
        {
            var session = await repository.FindByIdAsync(id, cancellationToken);
            if (session is null)
            {
                return Results.NotFound();
            }

            // Idempotent/terminal: ending an already-completed session just returns its current state.
            if (session.Status == SessionStatus.Completed)
            {
                return Results.Ok(ToResponse(session));
            }

            session.EndByUser();
            await repository.UpdateAsync(session, cancellationToken);

            return Results.Ok(ToResponse(session));
        });
    }

    private static SessionResponse ToResponse(PracticeSession session) => new(
        session.Id,
        SocialContextCatalog.ToWireKey(session.Context),
        session.Status.ToString().ToLowerInvariant(),
        session.CreatedAt,
        session.Persona is null ? null : ToPersonaSummary(session.Persona),
        session.EndedBy?.ToString().ToLowerInvariant(),
        session.EndedAt,
        session.Messages.Select(m => new MessageDto(
            m.Sender.ToString().ToLowerInvariant(),
            m.Content,
            m.SentAt,
            m.Nudge is null ? null : new NudgeDto(m.Nudge.TriggerTypes.ToList(), m.Nudge.Explanation, m.Nudge.Suggestion))).ToList());

    private static PersonaSummaryDto ToPersonaSummary(Persona persona)
    {
        var revealed = ToRevealedTraitDtos(persona.RevealedUnits());
        var remainingHiddenCount = persona.AllUnits().Count - persona.RevealedTraits.Count;
        return new PersonaSummaryDto(persona.AllUnits().Count, remainingHiddenCount, revealed);
    }

    private static IReadOnlyList<RevealedTraitDto> ToRevealedTraitDtos(IEnumerable<TraitUnit> units) =>
        units.Select(u => new RevealedTraitDto(u.Unit, LabelFor(u.Unit), u.Value)).ToList();

    private static string LabelFor(string unit) => unit switch
    {
        Persona.NameUnit => "Naam",
        Persona.AgeRangeUnit => "Leeftijd",
        Persona.EnergyLevelUnit => "Energieniveau",
        Persona.MoodUnit => "Stemming",
        _ when unit.StartsWith(Persona.InterestUnitPrefix) => "Interesse",
        _ => unit,
    };
}
