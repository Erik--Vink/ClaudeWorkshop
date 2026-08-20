using Anthropic.Foundry;
using Anthropic.Models.Messages;
using IceBreaker.Api.Domain;
using Microsoft.Extensions.Options;
using Message = IceBreaker.Api.Domain.Message;

namespace IceBreaker.Api.Llm;

/// <summary>
/// Evaluates a user message for coaching-nudge triggers by calling Claude via Microsoft Foundry.
/// Single attempt, no retry — NFR-001 requires silent failure, never a retry, and this must
/// never block or delay the persona's reply (evaluated only after the reply already succeeded).
/// </summary>
public class FoundryNudgeEvaluator(IOptions<FoundryOptions> options) : INudgeEvaluator
{
    private readonly FoundryOptions _options = options.Value;

    public async Task<NudgeEvaluation?> EvaluateAsync(
        Persona persona,
        IReadOnlyList<Message> conversation,
        CancellationToken cancellationToken = default)
    {
        var client = new AnthropicFoundryClient(new AnthropicFoundryApiKeyCredentials(_options.ApiKey, _options.BaseUrl));

        var systemInstruction = NudgePromptBuilder.BuildSystemInstruction(persona);
        var turns = ReplyPromptBuilder.MapHistory(conversation)
            .Append(new ConversationTurn("user", NudgePromptBuilder.FinalInstructionTurn))
            .Select(t => new MessageParam { Role = t.Role, Content = t.Content })
            .ToList();

        var response = await client.Messages.Create(
            new MessageCreateParams
            {
                Model = _options.Model,
                MaxTokens = 512,
                System = systemInstruction,
                Messages = turns,
            },
            cancellationToken);

        var text = string.Concat(response.Content
            .Select(block => block.TryPickText(out var textBlock) ? textBlock.Text : null)
            .Where(t => t is not null));

        return NudgeJson.Parse(text);
    }
}
