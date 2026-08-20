using IceBreaker.Api.Contracts;
using IceBreaker.Api.Domain;

namespace IceBreaker.Api.Endpoints;

public static class ContextEndpoints
{
    public static void MapContextEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/contexts");

        group.MapGet("/", (SocialContextCatalog catalog) =>
        {
            var dtos = catalog.GetActive()
                .Select(c => new SocialContextDto(SocialContextCatalog.ToWireKey(c.Key), c.Label, c.Description))
                .ToArray();

            return Results.Ok(dtos);
        });
    }
}
