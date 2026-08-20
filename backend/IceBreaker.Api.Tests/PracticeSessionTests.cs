using IceBreaker.Api.Domain;

namespace IceBreaker.Api.Tests;

public class PracticeSessionTests
{
    [Fact]
    public void CreateDraft_SetsExpectedInitialState()
    {
        var before = DateTimeOffset.UtcNow;

        var session = PracticeSession.CreateDraft(SocialContextKey.Feestje);

        Assert.NotEqual(Guid.Empty, session.Id);
        Assert.Equal(SocialContextKey.Feestje, session.Context);
        Assert.Equal(SessionStatus.Draft, session.Status);
        Assert.InRange(session.CreatedAt, before, DateTimeOffset.UtcNow);
    }

    [Fact]
    public void CreateDraft_GeneratesUniqueIdsPerSession()
    {
        var first = PracticeSession.CreateDraft(SocialContextKey.Werkvergadering);
        var second = PracticeSession.CreateDraft(SocialContextKey.Werkvergadering);

        Assert.NotEqual(first.Id, second.Id);
    }

    private static Persona CreatePersonaFor(PracticeSession session) => Persona.Create(
        session.Id, "Sanne", AgeRange.Twintiger, EnergyLevel.Hoog, "enthousiast",
        ["muziek", "reizen"], "Sanne is spontaan.");

    [Fact]
    public void AttachPersona_FromDraft_ActivatesSessionAndSetsPersona()
    {
        var session = PracticeSession.CreateDraft(SocialContextKey.Feestje);
        var persona = CreatePersonaFor(session);

        session.AttachPersona(persona);

        Assert.Equal(SessionStatus.Active, session.Status);
        Assert.Same(persona, session.Persona);
    }

    [Fact]
    public void AttachPersona_WhenAlreadyHasPersona_Throws()
    {
        var session = PracticeSession.CreateDraft(SocialContextKey.Feestje);
        session.AttachPersona(CreatePersonaFor(session));

        Assert.Throws<InvalidSessionTransitionException>(() => session.AttachPersona(CreatePersonaFor(session)));
    }

    private static PracticeSession CreateActiveSession()
    {
        var session = PracticeSession.CreateDraft(SocialContextKey.Feestje);
        session.AttachPersona(CreatePersonaFor(session));
        return session;
    }

    [Fact]
    public void AddUserMessage_WhenActive_AppendsUserMessage()
    {
        var session = CreateActiveSession();

        var message = session.AddUserMessage("Hoi!");

        Assert.Equal(MessageSender.User, message.Sender);
        Assert.Single(session.Messages);
    }

    [Fact]
    public void AddUserMessage_WhenNotActive_Throws()
    {
        var session = PracticeSession.CreateDraft(SocialContextKey.Feestje);

        Assert.Throws<InvalidSessionTransitionException>(() => session.AddUserMessage("Hoi!"));
    }

    [Fact]
    public void AddPersonaMessage_AppendsPersonaMessage()
    {
        var session = CreateActiveSession();
        session.AddUserMessage("Hoi!");

        var reply = session.AddPersonaMessage("Hallo!");

        Assert.Equal(MessageSender.Persona, reply.Sender);
        Assert.Equal(2, session.Messages.Count);
    }

    [Fact]
    public void Messages_AreOrderedBySentAt()
    {
        var session = CreateActiveSession();
        session.AddUserMessage("Eerste");
        session.AddPersonaMessage("Tweede");
        session.AddUserMessage("Derde");

        var contents = session.Messages.Select(m => m.Content).ToList();

        Assert.Equal(["Eerste", "Tweede", "Derde"], contents);
    }

    [Fact]
    public void EndByUser_SetsStatusEndedByAndEndedAtTogether()
    {
        var session = CreateActiveSession();
        var before = DateTimeOffset.UtcNow;

        session.EndByUser();

        Assert.Equal(SessionStatus.Completed, session.Status);
        Assert.Equal(SessionEndedBy.User, session.EndedBy);
        Assert.NotNull(session.EndedAt);
        Assert.InRange(session.EndedAt!.Value, before, DateTimeOffset.UtcNow);
    }

    [Fact]
    public void EndByPersona_SetsStatusEndedByAndEndedAtTogether()
    {
        var session = CreateActiveSession();

        session.EndByPersona();

        Assert.Equal(SessionStatus.Completed, session.Status);
        Assert.Equal(SessionEndedBy.Persona, session.EndedBy);
        Assert.NotNull(session.EndedAt);
    }

    [Fact]
    public void End_WhenAlreadyCompleted_Throws()
    {
        var session = CreateActiveSession();
        session.EndByUser();

        Assert.Throws<InvalidSessionTransitionException>(() => session.EndByPersona());
    }

    [Fact]
    public void AddUserMessage_AfterCompleted_Throws()
    {
        var session = CreateActiveSession();
        session.EndByUser();

        Assert.Throws<InvalidSessionTransitionException>(() => session.AddUserMessage("Nog iets?"));
    }

    [Fact]
    public void AttachNudgeToMessage_AttachesNudgeToTheGivenUserMessage()
    {
        var session = CreateActiveSession();
        var userMessage = session.AddUserMessage("Hoe gaat het?");
        session.AddPersonaMessage("Prima.");

        var nudge = session.AttachNudgeToMessage(
            userMessage.Id, new HashSet<string> { NudgeTriggerType.VlakkeVraag }, "uitleg", "advies");

        Assert.Same(nudge, session.Messages.Single(m => m.Id == userMessage.Id).Nudge);
    }

    [Fact]
    public void AttachNudgeToMessage_WithUnknownMessageId_Throws()
    {
        var session = CreateActiveSession();
        session.AddUserMessage("Hoi!");

        Assert.Throws<InvalidSessionTransitionException>(() => session.AttachNudgeToMessage(
            Guid.NewGuid(), new HashSet<string> { NudgeTriggerType.VlakkeVraag }, "uitleg", "advies"));
    }
}
