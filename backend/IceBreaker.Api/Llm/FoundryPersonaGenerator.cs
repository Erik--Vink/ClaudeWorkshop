using Anthropic.Foundry;
using Anthropic.Models.Messages;
using IceBreaker.Api.Domain;
using Microsoft.Extensions.Options;

namespace IceBreaker.Api.Llm;

/// <summary>Generates personas by calling Claude via Microsoft Foundry (ADR-001, ADR-002). Single attempt — retry is the caller's job.</summary>
public class FoundryPersonaGenerator(IOptions<FoundryOptions> options, SocialContextCatalog catalog) : IPersonaGenerator
{
    private readonly FoundryOptions _options = options.Value;

    public async Task<Persona> GenerateAsync(Guid sessionId, SocialContextKey context, CancellationToken cancellationToken = default)
    {
        var client = new AnthropicFoundryClient(new AnthropicFoundryApiKeyCredentials(_options.ApiKey, _options.BaseUrl));

        var contextEntry = catalog.GetActive().Single(c => c.Key == context);
        var prompt = PersonaPromptBuilder.Build(contextEntry);

        var response = await client.Messages.Create(
            new MessageCreateParams
            {
                Model = _options.Model,
                MaxTokens = 1024,
                Messages = [new MessageParam { Role = "user", Content = prompt }],
            },
            cancellationToken);

        var text = string.Concat(response.Content
            .Select(block => block.TryPickText(out var textBlock) ? textBlock.Text : null)
            .Where(t => t is not null));

        return PersonaJson.Parse(text, sessionId);
    }
}
