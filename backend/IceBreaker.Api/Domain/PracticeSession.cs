namespace IceBreaker.Api.Domain;

public enum SessionStatus
{
    Draft,
    Active,
    Completed,
}

public enum SessionEndedBy
{
    User,
    Persona,
}

public class InvalidSessionTransitionException(string message) : Exception(message);

/// <summary>
/// EF Core-mapped entity. Guards its own invariants (spec 001 §5.4): a session
/// always has a context, and starts life as Draft.
/// </summary>
public class PracticeSession
{
    private readonly List<Message> _messages = [];

    public Guid Id { get; private set; }
    public SocialContextKey Context { get; private set; }
    public SessionStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Persona? Persona { get; private set; }
    public SessionEndedBy? EndedBy { get; private set; }
    public DateTimeOffset? EndedAt { get; private set; }
    public IReadOnlyList<Message> Messages => _messages.OrderBy(m => m.SentAt).ToList();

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

    /// <summary>
    /// Attaches the persona generated for this session and activates it (spec 002 §5.4:
    /// a persona is generated once per session, at session start).
    /// </summary>
    public void AttachPersona(Persona persona)
    {
        if (Status != SessionStatus.Draft)
        {
            throw new InvalidSessionTransitionException(
                $"Cannot attach a persona to a session in status '{Status}'; must be Draft.");
        }

        if (Persona is not null)
        {
            throw new InvalidSessionTransitionException("This session already has a persona.");
        }

        Persona = persona;
        Status = SessionStatus.Active;
    }

    /// <summary>Appends a user message. Only allowed while the session is active (spec 005 §5.4).</summary>
    public Message AddUserMessage(string content)
    {
        if (Status != SessionStatus.Active)
        {
            throw new InvalidSessionTransitionException(
                $"Cannot add a message to a session in status '{Status}'; must be Active.");
        }

        var message = Message.Create(Id, MessageSender.User, content);
        _messages.Add(message);
        return message;
    }

    /// <summary>Appends the persona's reply. Always called right after a validated user turn.</summary>
    public Message AddPersonaMessage(string content)
    {
        var message = Message.Create(Id, MessageSender.Persona, content);
        _messages.Add(message);
        return message;
    }

    /// <summary>
    /// Attaches a coaching nudge to the given user message in this session (spec 009 §5.1).
    /// </summary>
    public Nudge AttachNudgeToMessage(Guid userMessageId, ISet<string> triggerTypes, string explanation, string suggestion)
    {
        var message = _messages.SingleOrDefault(m => m.Id == userMessageId)
            ?? throw new InvalidSessionTransitionException("Message not found in this session.");

        var nudge = Nudge.Create(message.Id, triggerTypes, explanation, suggestion);
        message.AttachNudge(nudge);
        return nudge;
    }

    public void EndByUser() => End(SessionEndedBy.User);

    public void EndByPersona() => End(SessionEndedBy.Persona);

    private void End(SessionEndedBy endedBy)
    {
        if (Status != SessionStatus.Active)
        {
            throw new InvalidSessionTransitionException(
                $"Cannot end a session in status '{Status}'; must be Active.");
        }

        Status = SessionStatus.Completed;
        EndedBy = endedBy;
        EndedAt = DateTimeOffset.UtcNow;
    }
}
