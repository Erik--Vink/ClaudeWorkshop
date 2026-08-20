using IceBreaker.Api.Domain;

namespace IceBreaker.Api.Tests;

public class PersonaTests
{
    private static Persona CreateSample(int interestCount = 3) => Persona.Create(
        Guid.NewGuid(),
        "Sanne",
        AgeRange.Twintiger,
        EnergyLevel.Hoog,
        "enthousiast",
        Enumerable.Range(0, interestCount).Select(i => $"interesse{i}").ToList(),
        "Sanne is spontaan en enthousiast.");

    [Fact]
    public void Create_WithFewerThanTwoInterests_Throws()
    {
        Assert.Throws<PersonaValidationException>(() => CreateSample(interestCount: 1));
    }

    [Fact]
    public void Create_WithMoreThanFourInterests_Throws()
    {
        Assert.Throws<PersonaValidationException>(() => CreateSample(interestCount: 5));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Create_WithTwoToFourInterests_Succeeds(int count)
    {
        var persona = CreateSample(interestCount: count);
        Assert.Equal(count, persona.Interests.Count);
    }

    [Fact]
    public void RevealedTraits_IsEmptyByDefault()
    {
        var persona = CreateSample();
        Assert.Empty(persona.RevealedTraits);
        Assert.False(persona.IsFullyRevealed);
    }

    [Fact]
    public void AllUnits_CountsFourFixedUnitsPlusOnePerInterest()
    {
        var persona = CreateSample(interestCount: 3);
        Assert.Equal(7, persona.AllUnits().Count);
    }

    [Fact]
    public void AllUnits_AreInCanonicalOrder()
    {
        var persona = CreateSample(interestCount: 2);
        var units = persona.AllUnits();

        Assert.Equal(Persona.NameUnit, units[0].Unit);
        Assert.Equal(Persona.AgeRangeUnit, units[1].Unit);
        Assert.Equal(Persona.EnergyLevelUnit, units[2].Unit);
        Assert.Equal(Persona.MoodUnit, units[3].Unit);
        Assert.Equal($"{Persona.InterestUnitPrefix}0", units[4].Unit);
        Assert.Equal($"{Persona.InterestUnitPrefix}1", units[5].Unit);
    }

    [Fact]
    public void RevealOne_RevealsUnitsInCanonicalOrder()
    {
        var persona = CreateSample(interestCount: 2);

        var first = persona.RevealOne();
        var second = persona.RevealOne();

        Assert.Equal(Persona.NameUnit, first!.Unit);
        Assert.Equal(Persona.AgeRangeUnit, second!.Unit);
        Assert.Equal(2, persona.RevealedTraits.Count);
    }

    [Fact]
    public void RevealOne_WhenAllRevealed_ReturnsNull()
    {
        var persona = CreateSample(interestCount: 2);
        persona.RevealAll();

        Assert.Null(persona.RevealOne());
    }

    [Fact]
    public void RevealAll_RevealsEveryUnit()
    {
        var persona = CreateSample(interestCount: 3);
        persona.RevealAll();

        Assert.True(persona.IsFullyRevealed);
        Assert.Equal(persona.AllUnits().Count, persona.RevealedTraits.Count);
    }

    [Fact]
    public void Reveal_IsOneDirectional()
    {
        var persona = CreateSample();
        persona.RevealOne();
        var revealedAfterOne = persona.RevealedTraits.Count;

        persona.RevealOne();
        Assert.True(persona.RevealedTraits.Count > revealedAfterOne);
        Assert.True(persona.RevealedTraits.Count >= revealedAfterOne);
    }

    [Fact]
    public void RevealOne_OnSingleInterest_RevealsOnlyThatOneInterest()
    {
        var persona = CreateSample(interestCount: 3);
        for (var i = 0; i < 4; i++)
        {
            persona.RevealOne(); // reveal name, age_range, energy_level, mood
        }

        var revealedInterest = persona.RevealOne();

        Assert.Equal($"{Persona.InterestUnitPrefix}0", revealedInterest!.Unit);
        Assert.Single(persona.RevealedUnits(), u => u.Unit.StartsWith(Persona.InterestUnitPrefix));
    }
}
