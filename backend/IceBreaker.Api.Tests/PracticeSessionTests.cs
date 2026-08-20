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
}
