using IceBreaker.Api.Domain;
using IceBreaker.Api.Llm;

namespace IceBreaker.Api.Tests;

public class ReplyJsonTests
{
    [Fact]
    public void Parse_ValidJson_ProducesReply()
    {
        const string json = """{ "antwoord": "Hallo daar!", "beeindigt": false }""";

        var reply = ReplyJson.Parse(json);

        Assert.Equal("Hallo daar!", reply.Content);
        Assert.False(reply.EndsConversation);
    }

    [Fact]
    public void Parse_TolerantOfSurroundingProse()
    {
        const string wrapped = "Hier is het antwoord:\n{ \"antwoord\": \"Dag!\", \"beeindigt\": true }\nLaat het weten.";

        var reply = ReplyJson.Parse(wrapped);

        Assert.Equal("Dag!", reply.Content);
        Assert.True(reply.EndsConversation);
    }

    [Fact]
    public void Parse_MissingBeeindigt_DefaultsToFalse()
    {
        const string json = """{ "antwoord": "Hallo!" }""";

        var reply = ReplyJson.Parse(json);

        Assert.False(reply.EndsConversation);
    }

    [Fact]
    public void Parse_MissingAntwoord_Throws()
    {
        const string json = """{ "beeindigt": false }""";

        Assert.Throws<ReplyValidationException>(() => ReplyJson.Parse(json));
    }

    [Fact]
    public void Parse_EmptyAntwoord_Throws()
    {
        const string json = """{ "antwoord": "   ", "beeindigt": false }""";

        Assert.Throws<ReplyValidationException>(() => ReplyJson.Parse(json));
    }

    [Fact]
    public void Parse_NotJson_Throws()
    {
        Assert.Throws<ReplyValidationException>(() => ReplyJson.Parse("dit is geen json"));
    }
}

public class ReplyPromptBuilderTests
{
    private static Persona CreateSample() => Persona.Create(
        Guid.NewGuid(), "Sanne", AgeRange.Twintiger, EnergyLevel.Hoog, "enthousiast",
        ["muziek", "reizen"], "Sanne is spontaan en enthousiast.");

    [Fact]
    public void BuildSystemInstruction_IncludesPersonaGrounding()
    {
        var instruction = ReplyPromptBuilder.BuildSystemInstruction(CreateSample());

        Assert.Contains("Sanne", instruction);
        Assert.Contains("enthousiast", instruction);
        Assert.Contains("hoog", instruction);
    }

    [Fact]
    public void MapHistory_MapsUserAndPersonaSendersToRoles()
    {
        var sessionId = Guid.NewGuid();
        var history = new List<Message>
        {
            Message.Create(sessionId, MessageSender.User, "Hoi"),
            Message.Create(sessionId, MessageSender.Persona, "Hallo"),
        };

        var turns = ReplyPromptBuilder.MapHistory(history);

        Assert.Equal("user", turns[0].Role);
        Assert.Equal("assistant", turns[1].Role);
    }
}
