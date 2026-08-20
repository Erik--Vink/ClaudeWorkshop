using System.Net.Http.Json;
using IceBreaker.Api.Contracts;
using IceBreaker.Api.Domain;
using IceBreaker.Api.Llm;

namespace IceBreaker.Api.Tests;

public class NudgeEndpointsTests : IAsyncLifetime
{
    private readonly FakeReplyGenerator _replyGenerator = new();
    private readonly FakeNudgeEvaluator _nudgeEvaluator = new();
    private IceBreakerApiFactory _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _factory = new IceBreakerApiFactory
        {
            PersonaGeneratorOverride = new FakePersonaGenerator(),
            ReplyGeneratorOverride = _replyGenerator,
            NudgeEvaluatorOverride = _nudgeEvaluator,
        };
        await _factory.InitializeDatabaseAsync();
        _client = _factory.CreateClient();
    }

    public Task DisposeAsync()
    {
        _client.Dispose();
        _factory.Dispose();
        return Task.CompletedTask;
    }

    private async Task<Guid> CreateActiveSessionAsync()
    {
        var createResponse = await _client.PostAsJsonAsync("/api/sessions", new CreateSessionRequest("feestje"));
        var created = await createResponse.Content.ReadFromJsonAsync<SessionResponse>();
        await _client.PostAsync($"/api/sessions/{created!.Id}/start", null);
        return created.Id;
    }

    [Fact]
    public async Task SendMessage_WhenEvaluatorReturnsTrigger_AttachesNudgeToUserMessage()
    {
        _nudgeEvaluator.Result = new NudgeEvaluation(
            new HashSet<string> { NudgeTriggerType.VlakkeVraag }, "De vraag was vlak.", "Stel een open vraag.");
        var id = await CreateActiveSessionAsync();

        var response = await _client.PostAsJsonAsync($"/api/sessions/{id}/messages", new SendMessageRequest("Hoe gaat het?"));
        var session = await response.Content.ReadFromJsonAsync<SessionResponse>();

        var userMessage = session!.Messages[0];
        Assert.Equal("user", userMessage.Sender);
        Assert.NotNull(userMessage.Nudge);
        Assert.Single(userMessage.Nudge!.TriggerTypes);
        Assert.Equal(NudgeTriggerType.VlakkeVraag, userMessage.Nudge.TriggerTypes[0]);
        Assert.Equal("De vraag was vlak.", userMessage.Nudge.Explanation);
        Assert.Equal("Stel een open vraag.", userMessage.Nudge.Suggestion);
    }

    [Fact]
    public async Task SendMessage_NudgeNeverAltersThePersonaReply()
    {
        _nudgeEvaluator.Result = new NudgeEvaluation(
            new HashSet<string> { NudgeTriggerType.VastgelopenGesprek }, "uitleg", "advies");
        var id = await CreateActiveSessionAsync();

        var response = await _client.PostAsJsonAsync($"/api/sessions/{id}/messages", new SendMessageRequest("Hoi!"));
        var session = await response.Content.ReadFromJsonAsync<SessionResponse>();

        var personaMessage = session!.Messages[1];
        Assert.Equal("persona", personaMessage.Sender);
        Assert.Equal(_replyGenerator.ReplyContent, personaMessage.Content);
        Assert.Null(personaMessage.Nudge);
    }

    [Fact]
    public async Task SendMessage_WithBothTriggers_ProducesOneCombinedNudge()
    {
        _nudgeEvaluator.Result = new NudgeEvaluation(
            new HashSet<string> { NudgeTriggerType.VastgelopenGesprek, NudgeTriggerType.VlakkeVraag },
            "Beide problemen.", "Doe dit beter.");
        var id = await CreateActiveSessionAsync();

        var response = await _client.PostAsJsonAsync($"/api/sessions/{id}/messages", new SendMessageRequest("Hoe gaat het?"));
        var session = await response.Content.ReadFromJsonAsync<SessionResponse>();

        var nudge = session!.Messages[0].Nudge;
        Assert.NotNull(nudge);
        Assert.Equal(2, nudge!.TriggerTypes.Count);
        Assert.Contains(NudgeTriggerType.VastgelopenGesprek, nudge.TriggerTypes);
        Assert.Contains(NudgeTriggerType.VlakkeVraag, nudge.TriggerTypes);
    }

    [Fact]
    public async Task SendMessage_WhenEvaluatorReturnsNull_NoNudgeIsAttached()
    {
        _nudgeEvaluator.Result = null;
        var id = await CreateActiveSessionAsync();

        var response = await _client.PostAsJsonAsync($"/api/sessions/{id}/messages", new SendMessageRequest("Wat vind jij het leukste aan reizen?"));
        var session = await response.Content.ReadFromJsonAsync<SessionResponse>();

        Assert.Null(session!.Messages[0].Nudge);
    }

    [Fact]
    public async Task SendMessage_WhenNudgeEvaluationThrows_ReplyStillSucceedsWithNoNudge()
    {
        _nudgeEvaluator.AlwaysThrows = true;
        var id = await CreateActiveSessionAsync();

        var response = await _client.PostAsJsonAsync($"/api/sessions/{id}/messages", new SendMessageRequest("Hoi!"));

        response.EnsureSuccessStatusCode();
        var session = await response.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.Equal(2, session!.Messages.Count);
        Assert.Equal(_replyGenerator.ReplyContent, session.Messages[1].Content);
        Assert.Null(session.Messages[0].Nudge);
    }

    [Fact]
    public async Task SendMessage_MultipleFlatQuestionsInARow_EachGetsItsOwnNudge()
    {
        _nudgeEvaluator.Result = new NudgeEvaluation(
            new HashSet<string> { NudgeTriggerType.VlakkeVraag }, "uitleg", "advies");
        var id = await CreateActiveSessionAsync();

        await _client.PostAsJsonAsync($"/api/sessions/{id}/messages", new SendMessageRequest("Hoe gaat het?"));
        var response = await _client.PostAsJsonAsync($"/api/sessions/{id}/messages", new SendMessageRequest("Alles goed?"));
        var session = await response.Content.ReadFromJsonAsync<SessionResponse>();

        var userMessages = session!.Messages.Where(m => m.Sender == "user").ToList();
        Assert.Equal(2, userMessages.Count);
        Assert.All(userMessages, m => Assert.NotNull(m.Nudge));
        Assert.Equal(2, _nudgeEvaluator.CallCount);
    }
}
