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
    public DbSet<CastedVeto> CastedVetos { get; set; } = null!;
    public DbSet<RoomAction> RoomActions { get; set; } = null!;
    public DbSet<GuestSession> GuestSessions { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder); // Required for Identity

        // ApplicationUser configuration
        modelBuilder.Entity<ApplicationUser>(entity =>
        {
            entity.HasIndex(e => e.DisplayName).IsUnique();
        });

        // GuestSession configuration
        modelBuilder.Entity<GuestSession>(entity =>
        {
            entity.HasKey(e => e.SessionId);
            entity.HasIndex(e => e.DisplayName).IsUnique();
            entity.HasIndex(e => e.ExpiresAt);
            entity.HasIndex(e => new { e.ExpiresAt, e.DisplayName });
        });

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
            entity.HasIndex(e => e.ExternalMovieId).IsUnique(); // Prevent duplicate TMDB movies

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
                .OnDelete(DeleteBehavior.Cascade); // Deleting list removes all its items

            entity.HasOne(e => e.Movie)
                .WithMany(m => m.MovieListItems)
                .HasForeignKey(e => e.MovieId)
                .OnDelete(DeleteBehavior.Restrict); // NEVER delete movies from DB when removing from lists
        });

        // VotingRoom configuration
        modelBuilder.Entity<VotingRoom>(entity =>
        {
            entity.HasKey(e => e.RoomId);
            entity.HasIndex(e => e.RoomCode).IsUnique();
            entity.HasIndex(e => e.ListId).IsUnique(); // One-to-one with MovieList
            entity.HasIndex(e => e.LastActivityAt);
            entity.HasIndex(e => new { e.IsActive, e.LastActivityAt });

            entity.HasOne(e => e.List)
                .WithOne(l => l.VotingRoom)
                .HasForeignKey<VotingRoom>(e => e.ListId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // RoomParticipant configuration
        modelBuilder.Entity<RoomParticipant>(entity =>
        {
            entity.HasKey(e => e.ParticipantId);
            entity.HasIndex(e => e.RoomId);
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => new { e.RoomId, e.IsMaster });

            // CHECK constraint for veto points
            entity.ToTable(t => t.HasCheckConstraint("CK_RoomParticipant_VetoPoints", "[VetoPointsRemaining] >= 0"));

            entity.HasOne(e => e.Room)
                .WithMany(r => r.Participants)
                .HasForeignKey(e => e.RoomId)
                .OnDelete(DeleteBehavior.Cascade);

            // UserId can be either an AspNetUsers.Id (authenticated user) OR a guestId (guest_xxx)
            // For guests, UserId contains "guest_xxx" which doesn't exist in AspNetUsers
            // Therefore, we do NOT create a foreign key constraint
            // The User navigation property is populated manually for authenticated users only
            entity.Ignore(e => e.User);
        });

        // CastedVeto configuration
        modelBuilder.Entity<CastedVeto>(entity =>
        {
            entity.HasKey(e => e.VetoId);
            entity.HasIndex(e => e.RoomId);
            entity.HasIndex(e => e.ParticipantId);
            entity.HasIndex(e => e.MovieId);
            entity.HasIndex(e => e.VetoedAt);
            entity.HasIndex(e => new { e.MovieId, e.IsActive });

            entity.HasOne(e => e.Room)
                .WithMany(r => r.CastedVetos)
                .HasForeignKey(e => e.RoomId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Participant)
                .WithMany(p => p.CastedVetos)
                .HasForeignKey(e => e.ParticipantId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Movie)
                .WithMany(m => m.CastedVetos)
                .HasForeignKey(e => e.MovieId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // RoomAction configuration
        modelBuilder.Entity<RoomAction>(entity =>
        {
            entity.HasKey(e => e.ActionId);
            entity.HasIndex(e => e.RoomId);
            entity.HasIndex(e => e.InitiatedBy);
            entity.HasIndex(e => e.OccurredAt);
            entity.HasIndex(e => new { e.RoomId, e.ActionType });

            entity.HasOne(e => e.Room)
                .WithMany(r => r.RoomActions)
                .HasForeignKey(e => e.RoomId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Initiator)
                .WithMany(p => p.InitiatedActions)
                .HasForeignKey(e => e.InitiatedBy)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(e => e.TargetMovie)
                .WithMany(m => m.RoomActions)
                .HasForeignKey(e => e.TargetMovieId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(e => e.TargetParticipant)
                .WithMany()
                .HasForeignKey(e => e.TargetParticipantId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }
}
