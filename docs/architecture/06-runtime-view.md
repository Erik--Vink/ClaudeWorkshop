# 6. Runtime View

<!-- Key runtime scenarios showing how building blocks interact -->

## Scenario 1: Start a practice session

1. User selects a social context on the frontend (data loaded from `GET /api/contexts`, served by `ContextEndpoints.MapContextEndpoints`, which returns `SocialContextCatalog.GetActive()`).
2. Frontend calls `POST /api/sessions` with the chosen `contextKey`. `SessionEndpoints` validates the key via `SocialContextCatalog.TryParseWireKey`/`IsValidKey`; an invalid key yields `400 CONTEXT_REQUIRED`.
3. On a valid key, the endpoint creates a session with `PracticeSession.CreateDraft(contextKey)` (status `Draft`) and persists it via `ISessionRepository.CreateAsync`. `201 Created` is returned with the session's location and a `SessionResponse` (persona is `null` at this point).
4. Frontend navigates to the session page (`SessionStartedComponent`), whose `ngOnInit`/`start()` immediately calls `POST /api/sessions/{id}/start` (in parallel with `GET /api/contexts` again, via `forkJoin`, to resolve the context label for display).
5. In `SessionEndpoints`, the `/start` handler loads the session; if `session.Persona` is already set (idempotent replay per spec 002 §5.4), it just returns the current state without generating again.
6. Otherwise it calls `IPersonaGenerator.GenerateAsync(session.Id, session.Context, ct)` — a real Azure AI Foundry call in production or a stub implementation — wrapped in `LlmRetry.ExecuteAsync`, which retries up to `FoundryOptions.MaxGenerationAttempts` times with no backoff, swallowing failures until the final attempt (whose exception is allowed to propagate).
7. On success, `session.AttachPersona(persona)` transitions the session `Draft → Active` (throws `InvalidSessionTransitionException` if the session isn't `Draft` or already has a persona — a domain invariant, not reachable through the idempotent check above in normal flow). The updated session is saved via `repository.UpdateAsync`.
8. The response is a `SessionResponse` containing a `PersonaSummaryDto` (`ToPersonaSummary`): total trait count and remaining-hidden count, but an empty `revealed` list — no persona traits are visible yet, only a placeholder/no-info persona summary is shown, until the user requests a hint.
9. The frontend's `SessionStartedComponent` sets `status = 'ready'`, stores the persona summary, the context label, and any existing messages, and renders the conversation UI.

## Scenario 2: Reveal a persona trait (hint)

1. User clicks a hint action; `SessionStartedComponent.openHintChoices()` shows the "all" vs "one" choice, then `requestHint(mode)` fires `POST /api/sessions/{id}/hints` with `{ mode }`.
2. `SessionEndpoints` loads the session. If `session.Persona` is `null` (session never started), it returns `409 SESSION_NOT_STARTED`.
3. If `request.Mode` isn't `"all"` or `"one"`, it returns `400 HINT_MODE_REQUIRED`.
4. The handler snapshots the currently-revealed unit keys, then calls `persona.RevealAll()` (marks every `TraitUnit` from `AllUnits()` as revealed) or `persona.RevealOne()` (reveals the next hidden unit in canonical order: name → age range → energy level → mood → each interest; returns `null`/no-op if nothing is left).
5. The session is saved via `repository.UpdateAsync`. The response (`HintResponse`) contains: all currently revealed traits, the traits newly revealed by this call, the remaining hidden count, and a `nothingLeft` flag (true only when nothing was hidden and nothing new got revealed).
6. Only ever-revealed traits are serialized anywhere in the API — `Persona.RevealedUnits()` filters `AllUnits()` down to `RevealedTraits`, so hidden traits never leave the backend.
7. Frontend merges the new `revealed`/`remainingHiddenCount` into its local persona signal and closes the hint-choice UI.

## Scenario 3: Send a chat message and get a reply

1. User types a message in `ConversationComponent` and calls `send()`, which calls `sessionApi.sendMessage(sessionId, content)` → `POST /api/sessions/{id}/messages` with `{ content }`.
2. `SessionEndpoints` loads the session, rejects blank content with `400 MESSAGE_REQUIRED`, and rejects a non-`Active` session with `409 SESSION_NOT_ACTIVE`.
3. `session.AddUserMessage(request.Content)` appends the user's `Message` to the in-memory session (only allowed while `Active`), but this is not yet persisted.
4. The handler calls `IReplyGenerator.GenerateAsync(session.Persona!, session.Messages, request.Content, ct)`, wrapped in `LlmRetry.ExecuteAsync` with the same `MaxGenerationAttempts` retry policy as persona generation. Per ADR-003, a single LLM call returns both the reply text and a natural-end flag (`{ antwoord, beeindigt }`), avoiding a second round-trip to detect conversation end.
5. On success: `session.AddPersonaMessage(reply.Content)` appends the persona's reply; if `reply.EndsConversation` is true, `session.EndByPersona()` is called in the same request, transitioning `Active → Completed` with `EndedBy = Persona`. The full session (both new messages, and possibly the completed status) is saved in one `repository.UpdateAsync` call.
6. The response is the full updated `SessionResponse`, including the new user and persona messages and current status. The frontend replaces its message list and status from this response, clears the draft, and resets `sendPending`.
7. If the request fails at any point after step 3, nothing is persisted at all — see Error/Edge Case Scenarios below.

## Scenario 4: End a session manually

1. User clicks "end" in `ConversationComponent.end()`, which calls `POST /api/sessions/{id}/end`.
2. `SessionEndpoints` loads the session. If it's already `Completed`, the handler is idempotent: it just returns the current `SessionResponse` without calling `EndByUser()` again (avoids the `InvalidSessionTransitionException` that `PracticeSession.End` would otherwise throw for a non-`Active` session).
3. Otherwise `session.EndByUser()` transitions `Active → Completed` with `EndedBy = User` and `EndedAt` set, and the session is saved via `repository.UpdateAsync`.
4. The response is the updated `SessionResponse`; the frontend sets `messages`/`status` from it, which flips `ConversationComponent.isCompleted` to `true` and disables further input.

## Error/Edge Case Scenarios

- **Persona/reply generation exhausts all retries.** `LlmRetry.ExecuteAsync` calls the generator up to `FoundryOptions.MaxGenerationAttempts` times, swallowing exceptions on all but the last attempt. If the last attempt also throws, the exception propagates out of the `try` block in `SessionEndpoints`. The `catch (Exception)` around both the `/start` and `/messages` handlers returns `502` (`PERSONA_GENERATION_FAILED` or `REPLY_GENERATION_FAILED` respectively) and — critically — nothing is persisted: `repository.UpdateAsync`/`SaveChanges` is never reached, so for `/start` the session stays `Draft` with no persona, and for `/messages` the in-memory `AddUserMessage` call is discarded with the request scope (the user's message is never saved). This is a deliberate transactional design (spec 005 EC-2): a failed generation leaves the session exactly as it was before the call, so the client can safely retry.
- **Sending a message to a non-Active session.** `POST /api/sessions/{id}/messages` on a `Draft` or `Completed` session returns `409 SESSION_NOT_ACTIVE` before any domain method is invoked.
- **Requesting a hint before the session has started.** `POST /api/sessions/{id}/hints` when `session.Persona` is `null` (no `/start` call yet, or it never succeeded) returns `409 SESSION_NOT_STARTED`.
- **Requesting a hint when everything is already revealed.** `persona.RevealOne()`/`RevealAll()` are no-ops once every `TraitUnit` in `AllUnits()` is in `RevealedTraits`. This is not an error: the handler still returns `200 OK` with a `HintResponse` whose `newlyRevealed` list is empty, `remainingHiddenCount` is `0`, and `nothingLeft` is `true`, so the frontend can show a "nothing left to reveal" state instead of an error.
- **Ending an already-completed session.** `POST /api/sessions/{id}/end` on a `Completed` session short-circuits before calling `EndByUser()`, returning the existing state unchanged (`200 OK`) rather than throwing `InvalidSessionTransitionException` — ending is treated as idempotent/terminal, not an error.
- **Session not found.** Every `SessionEndpoints` handler that loads a session by id returns a plain `404 Not Found` (no body) when `ISessionRepository.FindByIdAsync` returns `null`.
