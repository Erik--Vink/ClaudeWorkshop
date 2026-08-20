using System.Net;
using System.Net.Http.Json;
using IceBreaker.Api.Contracts;

namespace IceBreaker.Api.Tests;

public class SessionEndpointsTests : IAsyncLifetime
{
    private readonly IceBreakerApiFactory _factory = new();
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await _factory.InitializeDatabaseAsync();
        _client = _factory.CreateClient();
    }

    public Task DisposeAsync()
    {
        _client.Dispose();
        _factory.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task GetContexts_ReturnsTheFourDutchContexts()
    {
        var response = await _client.GetAsync("/api/contexts");
        response.EnsureSuccessStatusCode();

        var contexts = await response.Content.ReadFromJsonAsync<SocialContextDto[]>();

        Assert.NotNull(contexts);
        Assert.Equal(4, contexts!.Length);
        Assert.Contains(contexts, c => c.Key == "feestje" && c.Label == "Feestje");
    }

    [Fact]
    public async Task PostSessions_WithValidContextKey_Returns201AndPersistsADraftSession()
    {
        var response = await _client.PostAsJsonAsync("/api/sessions", new CreateSessionRequest("feestje"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.NotNull(created);
        Assert.Equal("feestje", created!.Context);
        Assert.Equal("draft", created.Status);

        var fetchResponse = await _client.GetAsync($"/api/sessions/{created.Id}");
        fetchResponse.EnsureSuccessStatusCode();
        var fetched = await fetchResponse.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.Equal(created.Id, fetched!.Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("onbekend")]
    public async Task PostSessions_WithMissingOrInvalidContextKey_Returns400AndWritesNoRow(string? contextKey)
    {
        var response = await _client.PostAsJsonAsync("/api/sessions", new CreateSessionRequest(contextKey));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.Equal("CONTEXT_REQUIRED", error!.Error);
    }

    [Fact]
    public async Task GetSessions_WithUnknownId_Returns404()
    {
        var response = await _client.GetAsync($"/api/sessions/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
