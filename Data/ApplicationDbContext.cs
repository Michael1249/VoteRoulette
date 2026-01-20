using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using MoviePickerApp.Models;

namespace MoviePickerApp.Data;

/// <summary>
/// Application database context with ASP.NET Core Identity
/// </summary>
public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    // DbSets for application entities
    public DbSet<MovieList> MovieLists { get; set; } = null!;
    public DbSet<ListAdmin> ListAdmins { get; set; } = null!;
    public DbSet<Movie> Movies { get; set; } = null!;
    public DbSet<MovieListItem> MovieListItems { get; set; } = null!;
    public DbSet<VotingRoom> VotingRooms { get; set; } = null!;
    public DbSet<RoomParticipant> RoomParticipants { get; set; } = null!;
    public DbSet<VetoHistory> VetoHistory { get; set; } = null!;
    public DbSet<SessionHistory> SessionHistory { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder); // Required for Identity

        // MovieList configuration
        modelBuilder.Entity<MovieList>(entity =>
        {
            entity.HasKey(e => e.ListId);
            entity.HasIndex(e => e.OwnerId);
            entity.HasIndex(e => e.CreatedAt);
            entity.HasIndex(e => e.Title);

            entity.HasOne(e => e.Owner)
                .WithMany(u => u.OwnedLists)
                .HasForeignKey(e => e.OwnerId)
                .OnDelete(DeleteBehavior.Restrict); // Don't cascade delete lists when user deleted
        });

        // ListAdmin configuration
        modelBuilder.Entity<ListAdmin>(entity =>
        {
            entity.HasKey(e => e.ListAdminId);
            entity.HasIndex(e => new { e.ListId, e.UserId }).IsUnique();
            entity.HasIndex(e => e.UserId);

            entity.HasOne(e => e.List)
                .WithMany(l => l.Admins)
                .HasForeignKey(e => e.ListId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.User)
                .WithMany(u => u.AdminPermissions)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.GrantedByUser)
                .WithMany()
                .HasForeignKey(e => e.GrantedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Movie configuration
        modelBuilder.Entity<Movie>(entity =>
        {
            entity.HasKey(e => e.MovieId);
            entity.HasIndex(e => e.Title);
            entity.HasIndex(e => e.ExternalMovieId);

            entity.HasOne(e => e.AddedBy)
                .WithMany(u => u.AddedMovies)
                .HasForeignKey(e => e.AddedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // MovieListItem configuration (junction table)
        modelBuilder.Entity<MovieListItem>(entity =>
        {
            entity.HasKey(e => e.MovieListItemId);
            entity.HasIndex(e => new { e.MovieListId, e.MovieId }).IsUnique();
            entity.HasIndex(e => e.MovieListId);
            entity.HasIndex(e => e.MovieId);

            entity.HasOne(e => e.MovieList)
                .WithMany(l => l.MovieListItems)
                .HasForeignKey(e => e.MovieListId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Movie)
                .WithMany(m => m.MovieListItems)
                .HasForeignKey(e => e.MovieId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // VotingRoom configuration
        modelBuilder.Entity<VotingRoom>(entity =>
        {
            entity.HasKey(e => e.RoomId);
            entity.HasIndex(e => e.RoomCode).IsUnique();
            entity.HasIndex(e => e.ListId);
            entity.HasIndex(e => e.LastActivityAt);
            entity.HasIndex(e => new { e.IsActive, e.LastActivityAt });

            entity.HasOne(e => e.List)
                .WithMany(l => l.VotingRooms)
                .HasForeignKey(e => e.ListId)
                .OnDelete(DeleteBehavior.Cascade); // Force delete even if room active

            entity.HasOne(e => e.SelectedMovie)
                .WithMany()
                .HasForeignKey(e => e.SelectedMovieId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // RoomParticipant configuration
        modelBuilder.Entity<RoomParticipant>(entity =>
        {
            entity.HasKey(e => e.ParticipantId);
            entity.HasIndex(e => e.RoomId);
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => new { e.RoomId, e.IsMaster });
            entity.HasIndex(e => new { e.RoomId, e.IsConnected });
            entity.HasIndex(e => e.ConnectionId);

            // CHECK constraint for veto points
            entity.ToTable(t => t.HasCheckConstraint("CK_RoomParticipant_VetoPoints", "[VetoPointsRemaining] >= 0"));

            entity.HasOne(e => e.Room)
                .WithMany(r => r.Participants)
                .HasForeignKey(e => e.RoomId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.SetNull); // Guests have null UserId
        });

        // VetoHistory configuration
        modelBuilder.Entity<VetoHistory>(entity =>
        {
            entity.HasKey(e => e.VetoId);
            entity.HasIndex(e => e.RoomId);
            entity.HasIndex(e => e.ParticipantId);
            entity.HasIndex(e => e.VetoedAt);

            entity.HasOne(e => e.Room)
                .WithMany(r => r.VetoHistory)
                .HasForeignKey(e => e.RoomId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Participant)
                .WithMany(p => p.VetoHistory)
                .HasForeignKey(e => e.ParticipantId)
                .OnDelete(DeleteBehavior.Restrict); // Keep history even if participant leaves

            entity.HasOne(e => e.Movie)
                .WithMany(m => m.VetoHistory)
                .HasForeignKey(e => e.MovieId)
                .OnDelete(DeleteBehavior.Restrict); // Keep history even if movie deleted
        });

        // SessionHistory configuration
        modelBuilder.Entity<SessionHistory>(entity =>
        {
            entity.HasKey(e => e.HistoryId);
            entity.HasIndex(e => e.RoomId);
            entity.HasIndex(e => e.ConcludedAt);

            entity.HasOne(e => e.Room)
                .WithMany(r => r.SessionHistory)
                .HasForeignKey(e => e.RoomId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.WinnerMovie)
                .WithMany()
                .HasForeignKey(e => e.WinnerMovieId)
                .OnDelete(DeleteBehavior.Restrict); // Keep history even if movie deleted
        });
    }
}
