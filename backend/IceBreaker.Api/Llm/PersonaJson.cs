using System.Text.Json;
using IceBreaker.Api.Domain;

namespace IceBreaker.Api.Llm;

/// <summary>Parses and validates the model's persona JSON. Pure, no I/O, no network.</summary>
public static class PersonaJson
{
    public static Persona Parse(string rawText, Guid sessionId)
    {
        var json = ExtractJsonObject(rawText);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new PersonaValidationException($"Persona response was not valid JSON: {ex.Message}");
        }

        using (document)
        {
            var root = document.RootElement;

            var name = ReadRequiredString(root, "naam");
            var ageRange = ReadRequiredEnum<AgeRange>(root, "leeftijdscategorie");
            var energyLevel = ReadRequiredEnum<EnergyLevel>(root, "energieniveau");
            var mood = ReadRequiredString(root, "stemming");
            var interests = ReadInterests(root);
            var behaviorDescription = ReadRequiredString(root, "gedragsbeschrijving");

            return Persona.Create(sessionId, name, ageRange, energyLevel, mood, interests, behaviorDescription);
        }
    }

    private static string ExtractJsonObject(string rawText)
    {
        var start = rawText.IndexOf('{');
        var end = rawText.LastIndexOf('}');

        if (start < 0 || end < start)
        {
            throw new PersonaValidationException("Persona response did not contain a JSON object.");
        }

        return rawText[start..(end + 1)];
    }

    private static string ReadRequiredString(JsonElement root, string field)
    {
        if (!root.TryGetProperty(field, out var value) || value.ValueKind != JsonValueKind.String)
        {
            throw new PersonaValidationException($"Persona response is missing required string field '{field}'.");
        }

        var text = value.GetString();
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new PersonaValidationException($"Persona response field '{field}' must not be empty.");
        }

        return text;
    }

    private static TEnum ReadRequiredEnum<TEnum>(JsonElement root, string field) where TEnum : struct, Enum
    {
        var text = ReadRequiredString(root, field);

        if (!Enum.TryParse<TEnum>(text, ignoreCase: true, out var parsed))
        {
            throw new PersonaValidationException(
                $"Persona response field '{field}' has unknown value '{text}' for enum {typeof(TEnum).Name}.");
        }

        return parsed;
    }

    private static IReadOnlyList<string> ReadInterests(JsonElement root)
    {
        if (!root.TryGetProperty("interesses", out var value) || value.ValueKind != JsonValueKind.Array)
        {
            throw new PersonaValidationException("Persona response is missing required array field 'interesses'.");
        }

        var interests = value.EnumerateArray()
            .Select(e => e.ValueKind == JsonValueKind.String ? e.GetString() : null)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s!)
            .ToList();

        if (interests.Count is < 2 or > 4)
        {
            throw new PersonaValidationException(
                $"Persona response field 'interesses' must have between 2 and 4 entries, got {interests.Count}.");
        }

        return interests;
    }
}
