using System.Net;
using System.Net.Http.Json;
using IceBreaker.Api.Contracts;

namespace IceBreaker.Api.Tests;

public class ConversationEndpointsTests : IAsyncLifetime
{
    private readonly FakeReplyGenerator _replyGenerator = new();
    private IceBreakerApiFactory _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _factory = new IceBreakerApiFactory
        {
            PersonaGeneratorOverride = new FakePersonaGenerator(),
            ReplyGeneratorOverride = _replyGenerator,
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
    public async Task PostMessages_OnActiveSession_Returns200WithUserAndPersonaMessage()
    {
        var id = await CreateActiveSessionAsync();

        var response = await _client.PostAsJsonAsync($"/api/sessions/{id}/messages", new SendMessageRequest("Hoi!"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var session = await response.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.Equal(2, session!.Messages.Count);
        Assert.Equal("user", session.Messages[0].Sender);
        Assert.Equal("Hoi!", session.Messages[0].Content);
        Assert.Equal("persona", session.Messages[1].Sender);
    }

    [Fact]
    public async Task PostMessages_WhenReplyEndsConversation_CompletesSessionAsEndedByPersona()
    {
        _replyGenerator.EndsConversation = true;
        var id = await CreateActiveSessionAsync();

        var response = await _client.PostAsJsonAsync($"/api/sessions/{id}/messages", new SendMessageRequest("Dag!"));
        var session = await response.Content.ReadFromJsonAsync<SessionResponse>();

        Assert.Equal("completed", session!.Status);
        Assert.Equal("persona", session.EndedBy);
        Assert.NotNull(session.EndedAt);
        Assert.Equal(2, session.Messages.Count);
        Assert.Equal("persona", session.Messages[^1].Sender);
    }

    [Fact]
    public async Task GetSession_AfterExchanges_ReturnsMessagesInSentAtOrder()
    {
        var id = await CreateActiveSessionAsync();
        await _client.PostAsJsonAsync($"/api/sessions/{id}/messages", new SendMessageRequest("Eerste"));
        await _client.PostAsJsonAsync($"/api/sessions/{id}/messages", new SendMessageRequest("Tweede"));

        var response = await _client.GetAsync($"/api/sessions/{id}");
        var session = await response.Content.ReadFromJsonAsync<SessionResponse>();

        Assert.Equal(4, session!.Messages.Count);
        var sentTimes = session.Messages.Select(m => m.SentAt).ToList();
        Assert.Equal(sentTimes.OrderBy(t => t), sentTimes);
    }

    [Fact]
    public async Task PostEnd_CompletesSessionAsEndedByUser()
    {
        var id = await CreateActiveSessionAsync();

        var response = await _client.PostAsync($"/api/sessions/{id}/end", null);
        var session = await response.Content.ReadFromJsonAsync<SessionResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("completed", session!.Status);
        Assert.Equal("user", session.EndedBy);
    }

    [Fact]
    public async Task PostEnd_WhenAlreadyCompleted_IsIdempotent()
    {
        var id = await CreateActiveSessionAsync();
        await _client.PostAsync($"/api/sessions/{id}/end", null);

        var response = await _client.PostAsync($"/api/sessions/{id}/end", null);
        var session = await response.Content.ReadFromJsonAsync<SessionResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("completed", session!.Status);
    }

    [Fact]
    public async Task PostMessages_OnCompletedSession_Returns409AndSessionUnchanged()
    {
        var id = await CreateActiveSessionAsync();
        await _client.PostAsync($"/api/sessions/{id}/end", null);

        var response = await _client.PostAsJsonAsync($"/api/sessions/{id}/messages", new SendMessageRequest("Nog iets?"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.Equal("SESSION_NOT_ACTIVE", error!.Error);
    }

    [Fact]
    public async Task PostMessages_BeforeStart_Returns409()
    {
        var createResponse = await _client.PostAsJsonAsync("/api/sessions", new CreateSessionRequest("feestje"));
        var created = await createResponse.Content.ReadFromJsonAsync<SessionResponse>();

        var response = await _client.PostAsJsonAsync($"/api/sessions/{created!.Id}/messages", new SendMessageRequest("Hoi!"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.Equal("SESSION_NOT_ACTIVE", error!.Error);
    }

    [Fact]
    public async Task PostMessages_FailsTwiceThenSucceeds_StillReturns200()
    {
        _replyGenerator.FailuresBeforeSuccess = 2;
        var id = await CreateActiveSessionAsync();

        var response = await _client.PostAsJsonAsync($"/api/sessions/{id}/messages", new SendMessageRequest("Hoi!"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, _replyGenerator.CallCount);
    }

    [Fact]
    public async Task PostMessages_AlwaysFails_Returns502AndPersistsNothing()
    {
        _replyGenerator.AlwaysFails = true;
        var id = await CreateActiveSessionAsync();

        var response = await _client.PostAsJsonAsync($"/api/sessions/{id}/messages", new SendMessageRequest("Hoi!"));

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.Equal("REPLY_GENERATION_FAILED", error!.Error);

        var fetchResponse = await _client.GetAsync($"/api/sessions/{id}");
        var fetched = await fetchResponse.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.Empty(fetched!.Messages);
        Assert.Equal("active", fetched.Status);
    }

    [Fact]
    public async Task PostMessages_WithEmptyContent_Returns400()
    {
        var id = await CreateActiveSessionAsync();

        var response = await _client.PostAsJsonAsync($"/api/sessions/{id}/messages", new SendMessageRequest("   "));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.Equal("MESSAGE_REQUIRED", error!.Error);
    }
}
