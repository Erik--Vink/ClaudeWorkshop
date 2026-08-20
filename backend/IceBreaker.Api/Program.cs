using IceBreaker.Api.Data;
using IceBreaker.Api.Domain;
using IceBreaker.Api.Endpoints;
using IceBreaker.Api.Llm;
using IceBreaker.Api.Repositories;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

const string AngularDevCorsPolicy = "AngularDev";

builder.Services.AddOpenApi();

builder.Services.AddSingleton<SocialContextCatalog>();

builder.Services.AddDbContext<IceBreakerDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("IceBreaker")));

builder.Services.AddScoped<ISessionRepository, EfSessionRepository>();

builder.Services.Configure<FoundryOptions>(builder.Configuration.GetSection("Foundry"));

if (!string.IsNullOrWhiteSpace(builder.Configuration["Foundry:ApiKey"]))
{
    builder.Services.AddScoped<IPersonaGenerator, FoundryPersonaGenerator>();
    builder.Services.AddScoped<IReplyGenerator, FoundryReplyGenerator>();
    builder.Services.AddScoped<INudgeEvaluator, FoundryNudgeEvaluator>();
}
else
{
    builder.Services.AddScoped<IPersonaGenerator, StubPersonaGenerator>();
    builder.Services.AddScoped<IReplyGenerator, StubReplyGenerator>();
    builder.Services.AddScoped<INudgeEvaluator, StubNudgeEvaluator>();
}

builder.Services.AddCors(options =>
{
    options.AddPolicy(AngularDevCorsPolicy, policy => policy
        .WithOrigins("http://localhost:4200")
        .AllowAnyHeader()
        .AllowAnyMethod());
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseCors(AngularDevCorsPolicy);
}

if (!app.Environment.IsEnvironment("Testing"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<IceBreakerDbContext>();
    db.Database.Migrate();
}

app.MapContextEndpoints();
app.MapSessionEndpoints();

app.Run();

// Exposed for WebApplicationFactory<Program> in integration tests.
public partial class Program;
