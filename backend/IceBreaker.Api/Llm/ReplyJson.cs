using System.Text.Json;

namespace IceBreaker.Api.Llm;

public class ReplyValidationException(string message) : Exception(message);

/// <summary>Parses and validates the model's reply JSON. Pure, no I/O, no network.</summary>
public static class ReplyJson
{
    public static GeneratedReply Parse(string rawText)
    {
        var json = ExtractJsonObject(rawText);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new ReplyValidationException($"Reply response was not valid JSON: {ex.Message}");
        }

        using (document)
        {
            var root = document.RootElement;

            if (!root.TryGetProperty("antwoord", out var contentValue) || contentValue.ValueKind != JsonValueKind.String)
            {
                throw new ReplyValidationException("Reply response is missing required string field 'antwoord'.");
            }

            var content = contentValue.GetString();
            if (string.IsNullOrWhiteSpace(content))
            {
                throw new ReplyValidationException("Reply response field 'antwoord' must not be empty.");
            }

            var endsConversation = false;
            if (root.TryGetProperty("beeindigt", out var endsValue) &&
                endsValue.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                endsConversation = endsValue.GetBoolean();
            }

            return new GeneratedReply(content, endsConversation);
        }
    }

    private static string ExtractJsonObject(string rawText)
    {
        var start = rawText.IndexOf('{');
        var end = rawText.LastIndexOf('}');

        if (start < 0 || end < start)
        {
            throw new ReplyValidationException("Reply response did not contain a JSON object.");
        }

        return rawText[start..(end + 1)];
    }
}
