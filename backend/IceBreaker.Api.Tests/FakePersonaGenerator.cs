using IceBreaker.Api.Domain;
using IceBreaker.Api.Llm;

namespace IceBreaker.Api.Tests;

/// <summary>Configurable test double for <see cref="IPersonaGenerator"/> — never calls the real Foundry client.</summary>
public class FakePersonaGenerator : IPersonaGenerator
{
    private int _calls;

    public int FailuresBeforeSuccess { get; set; }
    public bool AlwaysFails { get; set; }
    public int CallCount => _calls;

    public Task<Persona> GenerateAsync(Guid sessionId, SocialContextKey context, CancellationToken cancellationToken = default)
    {
        _calls++;

        if (AlwaysFails || _calls <= FailuresBeforeSuccess)
        {
            throw new InvalidOperationException("Simulated persona generation failure.");
        }

        var persona = Persona.Create(
            sessionId, "Testpersoon", AgeRange.Dertiger, EnergyLevel.Gemiddeld, "neutraal",
            ["testen", "lezen"], "Testpersoon is rustig en neutraal.");

        return Task.FromResult(persona);
    }
}
