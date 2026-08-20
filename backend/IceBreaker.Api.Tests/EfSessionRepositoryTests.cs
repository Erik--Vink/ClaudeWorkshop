using IceBreaker.Api.Data;
using IceBreaker.Api.Domain;
using IceBreaker.Api.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace IceBreaker.Api.Tests;

public class EfSessionRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly IceBreakerDbContext _dbContext;
    private readonly EfSessionRepository _repository;

    public EfSessionRepositoryTests()
    {
        // Real SQLite (kept-open in-memory connection), not the EF in-memory provider,
        // so the test exercises the actual relational/conversion behavior the app ships with.
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<IceBreakerDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new IceBreakerDbContext(options);
        _dbContext.Database.Migrate();
        _repository = new EfSessionRepository(_dbContext);
    }

    [Fact]
    public async Task CreateAsync_PersistsSession_AndFindByIdAsync_ReadsItBack()
    {
        var session = PracticeSession.CreateDraft(SocialContextKey.Netwerkevent);

        await _repository.CreateAsync(session);

        var found = await _repository.FindByIdAsync(session.Id);

        Assert.NotNull(found);
        Assert.Equal(session.Id, found!.Id);
        Assert.Equal(SocialContextKey.Netwerkevent, found.Context);
        Assert.Equal(SessionStatus.Draft, found.Status);
    }

    [Fact]
    public async Task CreateAsync_StoresEnumsAsReadableStrings()
    {
        var session = PracticeSession.CreateDraft(SocialContextKey.EersteWerkdag);
        await _repository.CreateAsync(session);

        await using var command = _connection.CreateCommand();
        command.CommandText = "SELECT Context, Status FROM PracticeSessions LIMIT 1";

        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal("eerste_werkdag", reader.GetString(0));
        Assert.Equal("draft", reader.GetString(1));
    }

    [Fact]
    public async Task FindByIdAsync_ReturnsNull_WhenSessionDoesNotExist()
    {
        var found = await _repository.FindByIdAsync(Guid.NewGuid());

        Assert.Null(found);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
        _connection.Dispose();
    }
}
