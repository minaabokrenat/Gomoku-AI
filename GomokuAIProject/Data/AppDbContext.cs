using GomokuAIProject.Models;
using Microsoft.EntityFrameworkCore;

namespace GomokuAIProject.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options)
            : base(options)
        {
        }

        public DbSet<User> Users { get; set; }
        public DbSet<Game> Games { get; set; }
        public DbSet<GameMove> GameMoves { get; set; }
        public DbSet<GameResult> GameResults { get; set; }
        public DbSet<PlayerStats> PlayerStats { get; set; }
        public DbSet<AISettings> AISettings { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();

            modelBuilder.Entity<Game>()
                .HasOne(g => g.User)
                .WithMany(u => u.Games)
                .HasForeignKey(g => g.UserId);

            modelBuilder.Entity<GameMove>()
                .HasOne(m => m.Game)
                .WithMany(g => g.Moves)
                .HasForeignKey(m => m.GameId);

            modelBuilder.Entity<GameResult>()
                .HasOne(r => r.Game)
                .WithOne(g => g.GameResult)
                .HasForeignKey<GameResult>(r => r.GameId);

            modelBuilder.Entity<PlayerStats>()
                .HasOne(s => s.User)
                .WithOne()
                .HasForeignKey<PlayerStats>(s => s.UserId);
        }
    }
}