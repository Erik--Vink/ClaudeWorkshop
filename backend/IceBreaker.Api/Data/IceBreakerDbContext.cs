using IceBreaker.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IceBreaker.Api.Data;

public class IceBreakerDbContext(DbContextOptions<IceBreakerDbContext> options) : DbContext(options)
{
    public DbSet<PracticeSession> Sessions => Set<PracticeSession>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var contextConverter = new ValueConverter<SocialContextKey, string>(
            key => SocialContextCatalog.ToWireKey(key),
            wireKey => SocialContextCatalog.FromWireKey(wireKey));

        var statusConverter = new ValueConverter<SessionStatus, string>(
            status => status.ToString().ToLowerInvariant(),
            value => Enum.Parse<SessionStatus>(value, ignoreCase: true));

        modelBuilder.Entity<PracticeSession>(entity =>
        {
            entity.ToTable("PracticeSessions");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Context).HasConversion(contextConverter).IsRequired();
            entity.Property(s => s.Status).HasConversion(statusConverter).IsRequired();
            entity.Property(s => s.CreatedAt).IsRequired();
        });
    }
}
