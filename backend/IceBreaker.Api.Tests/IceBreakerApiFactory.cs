using IceBreaker.Api.Data;
using IceBreaker.Api.Llm;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace IceBreaker.Api.Tests;

/// <summary>
/// Repoints the DbContext at a throwaway, migrated SQLite database per test host, and lets
/// tests swap in a fake <see cref="IPersonaGenerator"/> — the real Foundry client is never
/// called in any automated test.
/// </summary>
public class IceBreakerApiFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public IPersonaGenerator? PersonaGeneratorOverride { get; set; }
    public IReplyGenerator? ReplyGeneratorOverride { get; set; }
    public INudgeEvaluator? NudgeEvaluatorOverride { get; set; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _connection.Open();

        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<IceBreakerDbContext>>();
            services.AddDbContext<IceBreakerDbContext>(options => options.UseSqlite(_connection));

            if (PersonaGeneratorOverride is not null)
            {
                services.RemoveAll<IPersonaGenerator>();
                services.AddScoped(_ => PersonaGeneratorOverride);
            }

            if (ReplyGeneratorOverride is not null)
            {
                services.RemoveAll<IReplyGenerator>();
                services.AddScoped(_ => ReplyGeneratorOverride);
            }

            if (NudgeEvaluatorOverride is not null)
            {
                services.RemoveAll<INudgeEvaluator>();
                services.AddScoped(_ => NudgeEvaluatorOverride);
            }
        });
    }

    public async Task InitializeDatabaseAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IceBreakerDbContext>();
        await db.Database.MigrateAsync();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _connection.Dispose();
        }
    }
}
