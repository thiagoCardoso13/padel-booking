using Microsoft.EntityFrameworkCore;
using Padel.Domain;

namespace Padel.Infrastructure.Persistence;

public sealed class PadelDbContext(DbContextOptions<PadelDbContext> options) : DbContext(options)
{
    /// <summary>Shadow property: the hash lives in the database, not in the domain record.</summary>
    public const string PasswordHash = "PasswordHash";

    public DbSet<Court> Courts => Set<Court>();

    public DbSet<Player> Players => Set<Player>();

    public DbSet<Booking> Bookings => Set<Booking>();

    public DbSet<OpenMatch> OpenMatches => Set<OpenMatch>();

    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<Court>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(80);
            b.HasIndex(x => x.Name).IsUnique();
        });

        modelBuilder.Entity<Player>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(120);
            b.Property(x => x.Email).HasMaxLength(254);
            b.Property(x => x.Level).HasPrecision(3, 1);
            b.Property(x => x.Role).HasConversion<string>().HasMaxLength(16);
            b.Property<string?>(PasswordHash).HasMaxLength(200);
            b.HasIndex(x => x.Email).IsUnique();
        });

        modelBuilder.Entity<Booking>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.CourtId);
            b.Property(x => x.PlayerId);
            b.Property(x => x.CreatedAt);
            b.Property(x => x.HeldUntil);
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            b.Property(x => x.Price).HasConversion(m => m.Cents, cents => new Money(cents));
            b.ComplexProperty(x => x.Slot, s =>
            {
                s.Property(x => x.Start);
                s.Property(x => x.End);
            });
            b.HasOne<Court>().WithMany().HasForeignKey(x => x.CourtId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Player>().WithMany().HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => x.PlayerId);
            AddRowVersion(b);
        });

        modelBuilder.Entity<Notification>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(24);
            b.Property(x => x.Subject).HasMaxLength(200);
            b.Property(x => x.Body).HasMaxLength(2000);
            b.Property(x => x.DedupKey).HasMaxLength(120);
            b.Property(x => x.LastError).HasMaxLength(300);
            b.HasIndex(x => x.DedupKey).IsUnique();
            b.HasIndex(x => x.SentAt);
            b.HasOne<Player>().WithMany().HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<OpenMatch>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.OrganizerId);
            b.Property(x => x.BookingId);
            b.Property(x => x.CourtId);
            b.HasOne<Booking>().WithOne().HasForeignKey<OpenMatch>(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Court>().WithMany().HasForeignKey(x => x.CourtId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => x.Status);
            b.Property(x => x.LevelFrom).HasPrecision(3, 1);
            b.Property(x => x.LevelTo).HasPrecision(3, 1);
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            b.ComplexProperty(x => x.Slot, s =>
            {
                s.Property(x => x.Start);
                s.Property(x => x.End);
            });
            b.Ignore(x => x.Players);
            b.PrimitiveCollection<List<Guid>>("_players").HasColumnName("players");
            AddRowVersion(b);
        });
    }

    // PostgreSQL's own row version: a save fails if someone else changed the row meanwhile.
    private static void AddRowVersion<T>(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<T> b)
        where T : class =>
        b.Property<uint>("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
}
