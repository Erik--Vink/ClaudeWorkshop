namespace IceBreaker.Api.Contracts;

public record SocialContextDto(string Key, string Label, string Description);

public record CreateSessionRequest(string? ContextKey);

public record SessionResponse(Guid Id, string Context, string Status, DateTimeOffset CreatedAt);

public record ErrorResponse(string Error);
