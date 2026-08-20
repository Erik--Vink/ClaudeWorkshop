using IceBreaker.Api.Domain;

namespace IceBreaker.Api.Tests;

public class MessageTests
{
    [Fact]
    public void Create_SetsExpectedFields()
    {
        var sessionId = Guid.NewGuid();
        var before = DateTimeOffset.UtcNow;

        var message = Message.Create(sessionId, MessageSender.User, "Hoi!");

        Assert.NotEqual(Guid.Empty, message.Id);
        Assert.Equal(sessionId, message.SessionId);
        Assert.Equal(MessageSender.User, message.Sender);
        Assert.Equal("Hoi!", message.Content);
        Assert.InRange(message.SentAt, before, DateTimeOffset.UtcNow);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithEmptyOrWhitespaceContent_Throws(string content)
    {
        Assert.Throws<MessageValidationException>(() => Message.Create(Guid.NewGuid(), MessageSender.User, content));
    }
}
