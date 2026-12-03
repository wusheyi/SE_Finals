using Microsoft.EntityFrameworkCore;
using WebApp.Models;

namespace WebApp.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Venue> Venues => Set<Venue>();
    public DbSet<VenueSlot> VenueSlots => Set<VenueSlot>();
    public DbSet<Registration> Registrations => Set<Registration>();
    public DbSet<UserUpgrade> UserUpgrades => Set<UserUpgrade>();
    public DbSet<GameSession> GameSessions => Set<GameSession>();
    public DbSet<PondFish> PondFishes => Set<PondFish>();
    public DbSet<UserFoodInventory> UserFoodInventories => Set<UserFoodInventory>();
    public DbSet<UserPondDecoration> UserPondDecorations => Set<UserPondDecoration>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(u => u.StudentId).IsUnique();
        });

        modelBuilder.Entity<VenueSlot>(entity =>
        {
            entity.HasOne(s => s.Venue)
                .WithMany(v => v.Slots)
                .HasForeignKey(s => s.VenueId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(s => s.WinnerUser)
                .WithMany()
                .HasForeignKey(s => s.WinnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Registration>(entity =>
        {
            entity.HasIndex(r => new { r.VenueSlotId, r.UserId }).IsUnique();

            entity.HasOne(r => r.VenueSlot)
                .WithMany(s => s.Registrations)
                .HasForeignKey(r => r.VenueSlotId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(r => r.User)
                .WithMany(u => u.Registrations)
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<UserUpgrade>(entity =>
        {
            entity.HasIndex(u => new { u.UserId, u.UpgradeType }).IsUnique();

            entity.HasOne(u => u.User)
                .WithMany(usr => usr.Upgrades)
                .HasForeignKey(u => u.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<GameSession>(entity =>
        {
            entity.HasOne(g => g.VenueSlot)
                .WithMany(s => s.GameSessions)
                .HasForeignKey(g => g.VenueSlotId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(g => g.User)
                .WithMany(u => u.GameSessions)
                .HasForeignKey(g => g.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PondFish>(entity =>
        {
            entity.HasIndex(f => f.UserId);

            entity.HasOne(f => f.User)
                .WithMany(u => u.PondFishes)
                .HasForeignKey(f => f.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(f => f.SourceGameSession)
                .WithMany()
                .HasForeignKey(f => f.SourceGameSessionId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<UserFoodInventory>(entity =>
        {
            entity.HasIndex(i => new { i.UserId, i.FoodType }).IsUnique();

            entity.HasOne(i => i.User)
                .WithMany(u => u.FoodInventories)
                .HasForeignKey(i => i.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserPondDecoration>(entity =>
        {
            entity.HasIndex(d => new { d.UserId, d.DecorationType }).IsUnique();

            entity.HasOne(d => d.User)
                .WithMany(u => u.PondDecorations)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
