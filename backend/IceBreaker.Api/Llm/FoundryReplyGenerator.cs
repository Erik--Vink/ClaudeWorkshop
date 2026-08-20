using Anthropic.Foundry;
using Anthropic.Models.Messages;
using IceBreaker.Api.Domain;
using Microsoft.Extensions.Options;
using Message = IceBreaker.Api.Domain.Message;

namespace IceBreaker.Api.Llm;

/// <summary>Generates in-character replies by calling Claude via Microsoft Foundry (ADR-001, ADR-003). Single attempt — retry is the caller's job.</summary>
public class FoundryReplyGenerator(IOptions<FoundryOptions> options) : IReplyGenerator
{
    private readonly FoundryOptions _options = options.Value;

    public async Task<GeneratedReply> GenerateAsync(
        Persona persona,
        IReadOnlyList<Message> history,
        string userMessage,
        CancellationToken cancellationToken = default)
    {
        var client = new AnthropicFoundryClient(new AnthropicFoundryApiKeyCredentials(_options.ApiKey, _options.BaseUrl));

        var systemInstruction = ReplyPromptBuilder.BuildSystemInstruction(persona);
        var turns = ReplyPromptBuilder.MapHistory(history)
            .Append(new ConversationTurn("user", userMessage))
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

        return ReplyJson.Parse(text);
    }
}
