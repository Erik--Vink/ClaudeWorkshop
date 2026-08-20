using IceBreaker.Api.Domain;

namespace IceBreaker.Api.Tests;

public class SocialContextCatalogTests
{
    private readonly SocialContextCatalog _catalog = new();

    [Fact]
    public void GetActive_ReturnsExactlyTheFourRequiredContexts()
    {
        var wireKeys = _catalog.GetActive().Select(c => SocialContextCatalog.ToWireKey(c.Key)).ToArray();

        Assert.Equal(
            ["werkvergadering", "feestje", "netwerkevent", "eerste_werkdag"],
            wireKeys);
    }

    [Fact]
    public void GetActive_OnlyReturnsActiveContexts()
    {
        var active = _catalog.GetActive();

        Assert.All(active, c => Assert.True(c.IsActive));
    }

    [Theory]
    [InlineData("werkvergadering")]
    [InlineData("feestje")]
    [InlineData("netwerkevent")]
    [InlineData("eerste_werkdag")]
    public void IsValidKey_AcceptsKnownWireKeys(string wireKey)
    {
        Assert.True(_catalog.IsValidKey(wireKey));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("onbekend")]
    public void IsValidKey_RejectsUnknownOrMissingKeys(string? wireKey)
    {
        Assert.False(_catalog.IsValidKey(wireKey));
    }

    [Fact]
    public void AllDescriptions_AreAtMost150Characters()
    {
        Assert.All(_catalog.GetActive(), c => Assert.True(c.Description.Length <= 150));
    }
}
