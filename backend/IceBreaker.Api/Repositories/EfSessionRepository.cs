using IceBreaker.Api.Data;
using IceBreaker.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace IceBreaker.Api.Repositories;

public class EfSessionRepository(IceBreakerDbContext dbContext) : ISessionRepository
{
    public async Task<PracticeSession> CreateAsync(PracticeSession session, CancellationToken cancellationToken = default)
    {
        dbContext.Sessions.Add(session);
        await dbContext.SaveChangesAsync(cancellationToken);
        return session;
    }

    public Task<PracticeSession?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Sessions
            .Include(s => s.Persona)
            .Include(s => s.Messages)
            .ThenInclude(m => m.Nudge)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    public Task UpdateAsync(PracticeSession session, CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
