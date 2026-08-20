namespace IceBreaker.Api.Domain;

public enum SessionStatus
{
    Draft,
    Active,
    Completed,
}

/// <summary>
/// EF Core-mapped entity. Guards its own invariants (spec 001 §5.4): a session
/// always has a context, and starts life as Draft.
/// </summary>
public class PracticeSession
{
    public Guid Id { get; private set; }
    public SocialContextKey Context { get; private set; }
    public SessionStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    // EF Core requires a parameterless constructor for materialization.
    private PracticeSession()
    {
    }

    public static PracticeSession CreateDraft(SocialContextKey context) => new()
    {
        Id = Guid.NewGuid(),
        Context = context,
        Status = SessionStatus.Draft,
        CreatedAt = DateTimeOffset.UtcNow,
    };
}
