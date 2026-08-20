using IceBreaker.Api.Domain;
using IceBreaker.Api.Llm;

namespace IceBreaker.Api.Tests;

public class NudgeJsonTests
{
    [Fact]
    public void Parse_BothFalse_ReturnsNull()
    {
        const string json = """
            { "vastgelopen_gesprek": false, "vlakke_vraag": false, "uitleg": "", "advies": "" }
            """;

        var result = NudgeJson.Parse(json);

        Assert.Null(result);
    }

    [Fact]
    public void Parse_FlatQuestionTrigger_ReturnsEvaluation()
    {
        const string json = """
            {
              "vastgelopen_gesprek": false,
              "vlakke_vraag": true,
              "uitleg": "De vraag was gesloten.",
              "advies": "Stel een open vraag."
            }
            """;

        var result = NudgeJson.Parse(json);

        Assert.NotNull(result);
        Assert.Single(result!.TriggerTypes);
        Assert.Contains(NudgeTriggerType.VlakkeVraag, result.TriggerTypes);
        Assert.Equal("De vraag was gesloten.", result.Explanation);
        Assert.Equal("Stel een open vraag.", result.Suggestion);
    }

    [Fact]
    public void Parse_BothTriggers_ReturnsOneCombinedEvaluation()
    {
        const string json = """
            {
              "vastgelopen_gesprek": true,
              "vlakke_vraag": true,
              "uitleg": "Beide problemen.",
              "advies": "Doe dit beter."
            }
            """;

        var result = NudgeJson.Parse(json);

        Assert.NotNull(result);
        Assert.Equal(2, result!.TriggerTypes.Count);
        Assert.Contains(NudgeTriggerType.VastgelopenGesprek, result.TriggerTypes);
        Assert.Contains(NudgeTriggerType.VlakkeVraag, result.TriggerTypes);
    }

    [Fact]
    public void Parse_TolerantOfSurroundingProse()
    {
        const string wrapped = "Hier is de beoordeling:\n{ \"vastgelopen_gesprek\": true, \"vlakke_vraag\": false, \"uitleg\": \"x\", \"advies\": \"y\" }\nEinde.";

        var result = NudgeJson.Parse(wrapped);

        Assert.NotNull(result);
        Assert.Contains(NudgeTriggerType.VastgelopenGesprek, result!.TriggerTypes);
    }

    [Fact]
    public void Parse_TriggeredButMissingExplanation_Throws()
    {
        const string json = """
            { "vastgelopen_gesprek": true, "vlakke_vraag": false, "advies": "y" }
            """;

        Assert.Throws<NudgeValidationException>(() => NudgeJson.Parse(json));
    }

    [Fact]
    public void Parse_NotJson_Throws()
    {
        Assert.Throws<NudgeValidationException>(() => NudgeJson.Parse("dit is geen json"));
    }
}
