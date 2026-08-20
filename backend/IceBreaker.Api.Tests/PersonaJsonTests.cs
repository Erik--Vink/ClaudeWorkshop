using IceBreaker.Api.Domain;
using IceBreaker.Api.Llm;

namespace IceBreaker.Api.Tests;

public class PersonaJsonTests
{
    private const string ValidJson = """
        {
          "naam": "Sanne",
          "leeftijdscategorie": "twintiger",
          "energieniveau": "hoog",
          "stemming": "enthousiast",
          "interesses": ["muziek", "reizen", "fotografie"],
          "gedragsbeschrijving": "Sanne is uitbundig en spontaan."
        }
        """;

    [Fact]
    public void Parse_ValidJson_ProducesPersona()
    {
        var persona = PersonaJson.Parse(ValidJson, Guid.NewGuid());

        Assert.Equal("Sanne", persona.Name);
        Assert.Equal(AgeRange.Twintiger, persona.AgeRange);
        Assert.Equal(EnergyLevel.Hoog, persona.EnergyLevel);
        Assert.Equal("enthousiast", persona.Mood);
        Assert.Equal(3, persona.Interests.Count);
    }

    [Fact]
    public void Parse_TolerantOfSurroundingProse()
    {
        var wrapped = $"Hier is het persona:\n{ValidJson}\nLaat het me weten als je meer info nodig hebt.";

        var persona = PersonaJson.Parse(wrapped, Guid.NewGuid());

        Assert.Equal("Sanne", persona.Name);
    }

    [Fact]
    public void Parse_WithOnlyOneInterest_ThrowsValidationException()
    {
        var json = """
            {
              "naam": "Sanne",
              "leeftijdscategorie": "twintiger",
              "energieniveau": "hoog",
              "stemming": "enthousiast",
              "interesses": ["muziek"],
              "gedragsbeschrijving": "Sanne is uitbundig."
            }
            """;

        Assert.Throws<PersonaValidationException>(() => PersonaJson.Parse(json, Guid.NewGuid()));
    }

    [Fact]
    public void Parse_WithUnknownEnumToken_ThrowsValidationException()
    {
        var json = """
            {
              "naam": "Sanne",
              "leeftijdscategorie": "onbekend",
              "energieniveau": "hoog",
              "stemming": "enthousiast",
              "interesses": ["muziek", "reizen"],
              "gedragsbeschrijving": "Sanne is uitbundig."
            }
            """;

        Assert.Throws<PersonaValidationException>(() => PersonaJson.Parse(json, Guid.NewGuid()));
    }

    [Fact]
    public void Parse_WithMissingField_ThrowsValidationException()
    {
        var json = """
            {
              "naam": "Sanne",
              "leeftijdscategorie": "twintiger",
              "energieniveau": "hoog",
              "interesses": ["muziek", "reizen"],
              "gedragsbeschrijving": "Sanne is uitbundig."
            }
            """;

        Assert.Throws<PersonaValidationException>(() => PersonaJson.Parse(json, Guid.NewGuid()));
    }

    [Fact]
    public void Parse_NotJson_ThrowsValidationException()
    {
        Assert.Throws<PersonaValidationException>(() => PersonaJson.Parse("dit is geen json", Guid.NewGuid()));
    }
}
