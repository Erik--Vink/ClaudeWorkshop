using IceBreaker.Api.Domain;

namespace IceBreaker.Api.Llm;

/// <summary>
/// Deterministic, no-network persona generator used whenever no Foundry API key is configured
/// (ADR-002). Keeps dev/CI/E2E runnable and deterministic without credentials.
/// </summary>
public class StubPersonaGenerator : IPersonaGenerator
{
    public Task<Persona> GenerateAsync(Guid sessionId, SocialContextKey context, CancellationToken cancellationToken = default)
    {
        var persona = context switch
        {
            SocialContextKey.Werkvergadering => Persona.Create(
                sessionId, "Daan", AgeRange.Dertiger, EnergyLevel.Gemiddeld, "zakelijk en beleefd",
                ["projectplanning", "hardlopen", "koffie"],
                "Daan is beleefd en doelgericht, houdt het gesprek kort en to-the-point."),
            SocialContextKey.Feestje => Persona.Create(
                sessionId, "Sanne", AgeRange.Twintiger, EnergyLevel.Hoog, "enthousiast en spontaan",
                ["muziek festivals", "reizen", "fotografie"],
                "Sanne is uitbundig en houdt van luidruchtig, spontaan kletsen met nieuwe mensen."),
            SocialContextKey.Netwerkevent => Persona.Create(
                sessionId, "Youssef", AgeRange.Veertiger, EnergyLevel.Gemiddeld, "professioneel nieuwsgierig",
                ["ondernemerschap", "golfen", "podcasts"],
                "Youssef stelt gerichte vragen en is beleefd geïnteresseerd, maar bewaakt zijn tijd."),
            SocialContextKey.EersteWerkdag => Persona.Create(
                sessionId, "Fleur", AgeRange.Twintiger, EnergyLevel.Laag, "een beetje onzeker",
                ["tekenen", "boeken", "planten"],
                "Fleur is nieuw en een beetje verlegen, antwoordt kort totdat ze zich op haar gemak voelt."),
            _ => throw new PersonaValidationException($"No stub persona defined for context '{context}'."),
        };

        return Task.FromResult(persona);
    }
}
