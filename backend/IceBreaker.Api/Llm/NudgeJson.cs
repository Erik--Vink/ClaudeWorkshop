using System.Text.Json;
using IceBreaker.Api.Domain;

namespace IceBreaker.Api.Llm;

/// <summary>Parses and validates the model's nudge-evaluation JSON. Pure, no I/O, no network.</summary>
public static class NudgeJson
{
    public static NudgeEvaluation? Parse(string rawText)
    {
        var json = ExtractJsonObject(rawText);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new NudgeValidationException($"Nudge response was not valid JSON: {ex.Message}");
        }

        using (document)
        {
            var root = document.RootElement;

            var stalled = ReadBool(root, "vastgelopen_gesprek");
            var flat = ReadBool(root, "vlakke_vraag");

            if (!stalled && !flat)
            {
                return null;
            }

            var triggerTypes = new HashSet<string>();
            if (stalled)
            {
                triggerTypes.Add(NudgeTriggerType.VastgelopenGesprek);
            }

            if (flat)
            {
                triggerTypes.Add(NudgeTriggerType.VlakkeVraag);
            }

            var explanation = ReadRequiredString(root, "uitleg");
            var suggestion = ReadRequiredString(root, "advies");

            return new NudgeEvaluation(triggerTypes, explanation, suggestion);
        }
    }

    private static bool ReadBool(JsonElement root, string field) =>
        root.TryGetProperty(field, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            && value.GetBoolean();

    private static string ReadRequiredString(JsonElement root, string field)
    {
        if (!root.TryGetProperty(field, out var value) || value.ValueKind != JsonValueKind.String)
        {
            throw new NudgeValidationException($"Nudge response is missing required string field '{field}'.");
        }

        var text = value.GetString();
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new NudgeValidationException($"Nudge response field '{field}' must not be empty when a trigger fires.");
        }

        return text;
    }

    private static string ExtractJsonObject(string rawText)
    {
        var start = rawText.IndexOf('{');
        var end = rawText.LastIndexOf('}');

        if (start < 0 || end < start)
        {
            throw new NudgeValidationException("Nudge response did not contain a JSON object.");
        }

        return rawText[start..(end + 1)];
    }
}
