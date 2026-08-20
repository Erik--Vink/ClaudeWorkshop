using IceBreaker.Api.Domain;

namespace IceBreaker.Api.Repositories;

public interface ISessionRepository
{
    Task<PracticeSession> CreateAsync(PracticeSession session, CancellationToken cancellationToken = default);

    Task<PracticeSession?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task UpdateAsync(PracticeSession session, CancellationToken cancellationToken = default);
}
