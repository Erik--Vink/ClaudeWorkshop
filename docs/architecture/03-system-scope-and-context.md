# 3. System Scope and Context

## Business Context

IceBreaker is a personal, single-player practice tool (see `docs/product/story-map.md`). There is exactly one business-level communication partner — the end user practicing a conversation. There is no facilitator, coach, or other human/business partner; spec `docs/specs/002-get-matched-with-persona.md` and the broader story map establish this as personal-practice-only, not a facilitator/multi-user tool. The "AI persona" the user talks to is a capability of the system itself (backed by an external LLM, described under Technical Context below), not an independent business partner.

```
              chooses context, difficulty
              chats / plays question cards
   ┌──────┐  ───────────────────────────────▶   ┌──────────────┐
   │ User │                                     │  IceBreaker  │
   └──────┘  ◀───────────────────────────────   └──────────────┘
              persona, in-character replies,
              (coaching feedback — planned, story 009, not yet built)
```

| Communication Partner | Inputs | Outputs |
| --------------------- | ------ | ------- |
| User (practicing a social conversation) | Chosen social context and difficulty (`docs/specs/001-choose-social-context.md`); chat messages / question-card selections during the practice conversation (`docs/specs/005-have-a-practice-conversation.md`) | Generated AI persona with traits (`docs/specs/002-get-matched-with-persona.md`); in-character conversation replies; coaching feedback — specified in `docs/specs/009-real-time-coaching-nudge.md` but **not yet implemented** in the codebase |

## Technical Context

Three real technical interfaces exist today, all server-brokered — the browser never talks to the database or the LLM provider directly:

```
┌────────────────────┐   HTTP/JSON, /api/*        ┌──────────────────────────┐
│  Browser            │ ─────────────────────────▶ │  Backend API              │
│  Angular SPA         │  (dev: proxy.conf.json     │  IceBreaker.Api            │
│  (icebreaker-web)    │   localhost:4200→:5256;    │  ASP.NET Core              │
│                      │   prod: CORS policy)       │                            │
└────────────────────┘ ◀───────────────────────────  └──────────────────────────┘
                                                          │                │
                                                EF Core /  │                │ HTTPS (Anthropic.Foundry
                                                SQLite file │                │ client), server-side only
                                                            ▼                ▼
                                                  ┌──────────────┐   ┌──────────────────────────┐
                                                  │ icebreaker.db │   │ Microsoft Foundry          │
                                                  │ (local SQLite │   │ → Anthropic Claude          │
                                                  │  file)        │   │ (model: claude-sonnet-5)    │
                                                  └──────────────┘   └──────────────────────────┘
```

| Technical Interface | Description |
| -------------------- | ----------- |
| Browser ↔ Backend API | Angular SPA (`frontend/`) calls the ASP.NET Core API's `/api/*` endpoints over HTTP/JSON. In development, Angular's dev server proxies `/api` to `http://localhost:5256` per `frontend/proxy.conf.json` (wired up via the `serve.options.proxyConfig` in `frontend/angular.json`). In non-development environments, the API exposes an explicit CORS policy (`AngularDevCorsPolicy` in `backend/IceBreaker.Api/Program.cs`, currently scoped to `http://localhost:4200`) rather than same-origin serving. |
| Backend ↔ SQLite database | The API persists session data via EF Core (`AddDbContext<IceBreakerDbContext>` in `backend/IceBreaker.Api/Program.cs`) against a local SQLite file, `Data Source=icebreaker.db` (`backend/IceBreaker.Api/appsettings.json`). This is a file on disk, not a networked database service; migrations run automatically at startup outside the `Testing` environment. |
| Backend ↔ Anthropic Claude via Microsoft Foundry | Per ADR `docs/architecture/adr/001-llm-provider-for-persona-and-conversation.md`, persona generation and conversation replies are produced by Anthropic's Claude models accessed through Microsoft Foundry. The backend calls this via `FoundryPersonaGenerator` / `FoundryReplyGenerator` (`backend/IceBreaker.Api/Llm/`), configured through the `Foundry` section of `appsettings.json` (`ApiKey`, `BaseUrl`, `Model: claude-sonnet-5`, `MaxGenerationAttempts`). The API key is never committed — it's supplied locally via `dotnet user-secrets`. If no API key is configured, the app falls back to `StubPersonaGenerator` / `StubReplyGenerator` (see `Program.cs`) instead of calling Foundry. This call happens entirely server-side; the browser never receives or uses the Foundry key. The coaching-nudge LLM usage named in ADR-001 (story 009) has no corresponding generator yet and is not part of the current technical context. |
