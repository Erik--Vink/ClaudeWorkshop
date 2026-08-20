using System.Net;
using System.Net.Http.Json;
using IceBreaker.Api.Contracts;

namespace IceBreaker.Api.Tests;

public class SessionPersonaEndpointsTests : IAsyncLifetime
{
    private readonly FakePersonaGenerator _generator = new();
    private IceBreakerApiFactory _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _factory = new IceBreakerApiFactory { PersonaGeneratorOverride = _generator };
        await _factory.InitializeDatabaseAsync();
        _client = _factory.CreateClient();
    }

    public Task DisposeAsync()
    {
        _client.Dispose();
        _factory.Dispose();
        return Task.CompletedTask;
    }

    private async Task<Guid> CreateDraftSessionAsync(string contextKey = "feestje")
    {
        var response = await _client.PostAsJsonAsync("/api/sessions", new CreateSessionRequest(contextKey));
        var created = await response.Content.ReadFromJsonAsync<SessionResponse>();
        return created!.Id;
    }

    [Fact]
    public async Task Start_Success_ActivatesSessionWithPersonaAndZeroRevealedTraits()
    {
        var id = await CreateDraftSessionAsync();

        var response = await _client.PostAsync($"/api/sessions/{id}/start", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var session = await response.Content.ReadFromJsonAsync<SessionResponse>();

        Assert.Equal("active", session!.Status);
        Assert.NotNull(session.Persona);
        Assert.Empty(session.Persona!.Revealed);
        Assert.True(session.Persona.TotalTraitUnits > 0);
        Assert.Equal(session.Persona.TotalTraitUnits, session.Persona.RemainingHiddenCount);
    }

    [Fact]
    public async Task Start_FailsTwiceThenSucceeds_StillReturns200()
    {
        _generator.FailuresBeforeSuccess = 2;
        var id = await CreateDraftSessionAsync();

        var response = await _client.PostAsync($"/api/sessions/{id}/start", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, _generator.CallCount);
    }

    [Fact]
    public async Task Start_AlwaysFails_Returns502AndSessionStaysDraft()
    {
        _generator.AlwaysFails = true;
        var id = await CreateDraftSessionAsync();

        var response = await _client.PostAsync($"/api/sessions/{id}/start", null);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.Equal("PERSONA_GENERATION_FAILED", error!.Error);

        var fetchResponse = await _client.GetAsync($"/api/sessions/{id}");
        var fetched = await fetchResponse.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.Equal("draft", fetched!.Status);
        Assert.Null(fetched.Persona);
    }

    [Fact]
    public async Task Start_CalledTwice_IsIdempotent()
    {
        var id = await CreateDraftSessionAsync();

        var first = await _client.PostAsync($"/api/sessions/{id}/start", null);
        var firstSession = await first.Content.ReadFromJsonAsync<SessionResponse>();

        var second = await _client.PostAsync($"/api/sessions/{id}/start", null);
        var secondSession = await second.Content.ReadFromJsonAsync<SessionResponse>();

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(firstSession!.Persona!.TotalTraitUnits, secondSession!.Persona!.TotalTraitUnits);
        Assert.Equal(1, _generator.CallCount);
    }

    [Fact]
    public async Task Hints_All_RevealsEveryUnit()
    {
        var id = await CreateDraftSessionAsync();
        await _client.PostAsync($"/api/sessions/{id}/start", null);

        var response = await _client.PostAsJsonAsync($"/api/sessions/{id}/hints", new HintRequest("all"));
        var hint = await response.Content.ReadFromJsonAsync<HintResponse>();

        Assert.Equal(0, hint!.RemainingHiddenCount);
        Assert.False(hint.NothingLeft);
        Assert.Equal(hint.Revealed.Count, hint.NewlyRevealed.Count);
    }

    [Fact]
    public async Task Hints_One_RevealsExactlyOneUnitInCanonicalOrder()
    {
        var id = await CreateDraftSessionAsync();
        await _client.PostAsync($"/api/sessions/{id}/start", null);

        var response = await _client.PostAsJsonAsync($"/api/sessions/{id}/hints", new HintRequest("one"));
        var hint = await response.Content.ReadFromJsonAsync<HintResponse>();

        Assert.Single(hint!.NewlyRevealed);
        Assert.Equal("name", hint.NewlyRevealed[0].Unit);
    }

    [Fact]
    public async Task Hints_WhenFullyRevealed_ReturnsNothingLeft()
    {
        var id = await CreateDraftSessionAsync();
        await _client.PostAsync($"/api/sessions/{id}/start", null);
        await _client.PostAsJsonAsync($"/api/sessions/{id}/hints", new HintRequest("all"));

        var response = await _client.PostAsJsonAsync($"/api/sessions/{id}/hints", new HintRequest("all"));
        var hint = await response.Content.ReadFromJsonAsync<HintResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(hint!.NothingLeft);
        Assert.Empty(hint.NewlyRevealed);
    }

    [Fact]
    public async Task Hints_BeforeStart_Returns409()
    {
        var id = await CreateDraftSessionAsync();

        var response = await _client.PostAsJsonAsync($"/api/sessions/{id}/hints", new HintRequest("all"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.Equal("SESSION_NOT_STARTED", error!.Error);
    }

    [Fact]
    public async Task GetSession_AfterPartialReveal_OnlySerializesRevealedValues()
    {
        var id = await CreateDraftSessionAsync();
        await _client.PostAsync($"/api/sessions/{id}/start", null);
        await _client.PostAsJsonAsync($"/api/sessions/{id}/hints", new HintRequest("one"));

        var response = await _client.GetAsync($"/api/sessions/{id}");
        var session = await response.Content.ReadFromJsonAsync<SessionResponse>();

        Assert.Single(session!.Persona!.Revealed);
        Assert.Equal("name", session.Persona.Revealed[0].Unit);
        Assert.True(session.Persona.RemainingHiddenCount > 0);
    }
}
