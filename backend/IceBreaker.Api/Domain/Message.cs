namespace IceBreaker.Api.Domain;

public enum MessageSender
{
    User,
    Persona,
}

public class MessageValidationException(string message) : Exception(message);

/// <summary>EF Core-mapped entity. A single turn in the conversation (spec 005 §5.1).</summary>
public class Message
{
    public Guid Id { get; private set; }
    public Guid SessionId { get; private set; }
    public MessageSender Sender { get; private set; }
    public string Content { get; private set; } = null!;
    public DateTimeOffset SentAt { get; private set; }
    public Nudge? Nudge { get; private set; }

    // EF Core requires a parameterless constructor for materialization.
    private Message()
    {
    }

    public static Message Create(Guid sessionId, MessageSender sender, string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new MessageValidationException("Message content must not be empty.");
        }

        return new Message
        {
            Id = Guid.NewGuid(),
            SessionId = sessionId,
            Sender = sender,
            Content = content,
            SentAt = DateTimeOffset.UtcNow,
        };
    }

    /// <summary>Attaches a coaching nudge to this message. Only ever valid for a user message (spec 009 §5.4).</summary>
    public void AttachNudge(Nudge nudge)
    {
        if (Sender != MessageSender.User)
        {
            throw new NudgeValidationException("A Nudge can only be attached to a user message.");
        }

        if (Nudge is not null)
        {
            throw new NudgeValidationException("This message already has a nudge.");
        }

        Nudge = nudge;
    }
}
