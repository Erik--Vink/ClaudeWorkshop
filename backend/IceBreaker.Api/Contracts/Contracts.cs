namespace IceBreaker.Api.Contracts;

public record SocialContextDto(string Key, string Label, string Description);

public record CreateSessionRequest(string? ContextKey);

public record RevealedTraitDto(string Unit, string Label, string Value);

public record PersonaSummaryDto(int TotalTraitUnits, int RemainingHiddenCount, IReadOnlyList<RevealedTraitDto> Revealed);

public record NudgeDto(IReadOnlyList<string> TriggerTypes, string Explanation, string Suggestion);

public record MessageDto(string Sender, string Content, DateTimeOffset SentAt, NudgeDto? Nudge);

public record SessionResponse(
    Guid Id,
    string Context,
    string Status,
    DateTimeOffset CreatedAt,
    PersonaSummaryDto? Persona,
    string? EndedBy,
    DateTimeOffset? EndedAt,
    IReadOnlyList<MessageDto> Messages);

public record HintRequest(string? Mode);

public record HintResponse(
    IReadOnlyList<RevealedTraitDto> Revealed,
    IReadOnlyList<RevealedTraitDto> NewlyRevealed,
    int RemainingHiddenCount,
    bool NothingLeft);

public record SendMessageRequest(string? Content);

public record ErrorResponse(string Error);
