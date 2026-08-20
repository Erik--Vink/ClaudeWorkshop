using System.Text.Json;
using IceBreaker.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IceBreaker.Api.Data;

public class IceBreakerDbContext(DbContextOptions<IceBreakerDbContext> options) : DbContext(options)
{
    public DbSet<PracticeSession> Sessions => Set<PracticeSession>();
    public DbSet<Persona> Personas => Set<Persona>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<Nudge> Nudges => Set<Nudge>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var contextConverter = new ValueConverter<SocialContextKey, string>(
            key => SocialContextCatalog.ToWireKey(key),
            wireKey => SocialContextCatalog.FromWireKey(wireKey));

        var statusConverter = new ValueConverter<SessionStatus, string>(
            status => status.ToString().ToLowerInvariant(),
            value => Enum.Parse<SessionStatus>(value, ignoreCase: true));

        var endedByConverter = new ValueConverter<SessionEndedBy?, string?>(
            value => value == null ? null : value.Value.ToString().ToLowerInvariant(),
            value => value == null ? null : Enum.Parse<SessionEndedBy>(value, ignoreCase: true));

        var ageRangeConverter = new ValueConverter<AgeRange, string>(
            value => value.ToString().ToLowerInvariant(),
            value => Enum.Parse<AgeRange>(value, ignoreCase: true));

        var energyLevelConverter = new ValueConverter<EnergyLevel, string>(
            value => value.ToString().ToLowerInvariant(),
            value => Enum.Parse<EnergyLevel>(value, ignoreCase: true));

        var messageSenderConverter = new ValueConverter<MessageSender, string>(
            value => value.ToString().ToLowerInvariant(),
            value => Enum.Parse<MessageSender>(value, ignoreCase: true));

        var stringListConverter = new ValueConverter<IReadOnlyList<string>, string>(
            list => JsonSerializer.Serialize(list, (JsonSerializerOptions?)null),
            json => JsonSerializer.Deserialize<List<string>>(json, (JsonSerializerOptions?)null) ?? new List<string>());

        var stringListComparer = new ValueComparer<IReadOnlyList<string>>(
            (a, b) => (a ?? new List<string>()).SequenceEqual(b ?? new List<string>()),
            list => list.Aggregate(0, (hash, item) => HashCode.Combine(hash, item.GetHashCode())),
            list => list.ToList());

        var stringSetConverter = new ValueConverter<ISet<string>, string>(
            set => JsonSerializer.Serialize(set, (JsonSerializerOptions?)null),
            json => JsonSerializer.Deserialize<HashSet<string>>(json, (JsonSerializerOptions?)null) ?? new HashSet<string>());

        var stringSetComparer = new ValueComparer<ISet<string>>(
            (a, b) => (a ?? new HashSet<string>()).SetEquals(b ?? new HashSet<string>()),
            set => set.Aggregate(0, (hash, item) => HashCode.Combine(hash, item.GetHashCode())),
            set => new HashSet<string>(set));

        modelBuilder.Entity<PracticeSession>(entity =>
        {
            entity.ToTable("PracticeSessions");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Id).ValueGeneratedNever(); // Id is always app-generated (PracticeSession.CreateDraft).
            entity.Property(s => s.Context).HasConversion(contextConverter).IsRequired();
            entity.Property(s => s.Status).HasConversion(statusConverter).IsRequired();
            entity.Property(s => s.CreatedAt).IsRequired();
            entity.Property(s => s.EndedBy).HasConversion(endedByConverter);
            entity.Property(s => s.EndedAt);

            entity.HasOne(s => s.Persona)
                .WithOne()
                .HasForeignKey<Persona>("SessionId")
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(s => s.Messages)
                .WithOne()
                .HasForeignKey(m => m.SessionId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Navigation(s => s.Messages).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<Persona>(entity =>
        {
            entity.ToTable("Personas");
            entity.HasKey(p => p.Id);
            // Id is always app-generated (Persona.Create). Without this, EF's fixup-based
            // Added/Modified detection for entities attached only via navigation (not an
            // explicit .Add()) misclassifies a pre-set, non-empty Guid key as "already exists".
            entity.Property(p => p.Id).ValueGeneratedNever();
            entity.Property(p => p.Name).IsRequired();
            entity.Property(p => p.AgeRange).HasConversion(ageRangeConverter).IsRequired();
            entity.Property(p => p.EnergyLevel).HasConversion(energyLevelConverter).IsRequired();
            entity.Property(p => p.Mood).IsRequired();
            entity.Property(p => p.SystemPromptSeed).IsRequired();

            entity.Property(p => p.Interests)
                .HasConversion(stringListConverter, stringListComparer)
                .IsRequired();

            entity.Property(p => p.RevealedTraits)
                .HasConversion(stringSetConverter, stringSetComparer)
                .IsRequired();

            entity.HasIndex("SessionId").IsUnique();
        });

        modelBuilder.Entity<Message>(entity =>
        {
            entity.ToTable("Messages");
            entity.HasKey(m => m.Id);
            // Same fixup reasoning as Persona.Id/PracticeSession.Id above.
            entity.Property(m => m.Id).ValueGeneratedNever();
            entity.Property(m => m.Sender).HasConversion(messageSenderConverter).IsRequired();
            entity.Property(m => m.Content).IsRequired();
            entity.Property(m => m.SentAt).IsRequired();

            entity.HasIndex(m => new { m.SessionId, m.SentAt });

            entity.HasOne(m => m.Nudge)
                .WithOne()
                .HasForeignKey<Nudge>(n => n.MessageId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Nudge>(entity =>
        {
            entity.ToTable("Nudges");
            entity.HasKey(n => n.Id);
            // Same fixup reasoning as Persona.Id/PracticeSession.Id/Message.Id above.
            entity.Property(n => n.Id).ValueGeneratedNever();
            entity.Property(n => n.Explanation).IsRequired();
            entity.Property(n => n.Suggestion).IsRequired();
            entity.Property(n => n.CreatedAt).IsRequired();

            entity.Property(n => n.TriggerTypes)
                .HasConversion(stringSetConverter, stringSetComparer)
                .IsRequired();

            entity.HasIndex(n => n.MessageId).IsUnique();
        });
    }
}
