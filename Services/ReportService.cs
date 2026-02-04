using System.Text;
using Microsoft.EntityFrameworkCore;
using MoviePickerApp.Data;

namespace MoviePickerApp.Services;

/// <summary>
/// Service for generating reports with multiple columns, rows, date-time stamps, and titles.
/// Complies with Task 3 reporting requirements.
/// </summary>
public interface IReportService
{
    /// <summary>
    /// Generate a CSV report of all room activity.
    /// </summary>
    Task<byte[]> GenerateRoomActivityReportAsync(Guid roomId);
}

public class ReportService : IReportService
{
    private readonly ApplicationDbContext _context;

    public ReportService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<byte[]> GenerateRoomActivityReportAsync(Guid roomId)
    {
        // Get room information
        var room = await _context.VotingRooms
            .Include(r => r.List)
            .FirstOrDefaultAsync(r => r.RoomId == roomId);

        if (room == null)
        {
            throw new InvalidOperationException($"Room {roomId} not found");
        }

        // Get all actions with related data
        var actions = await _context.RoomActions
            .Where(a => a.RoomId == roomId)
            .Include(a => a.Initiator)
            .OrderBy(a => a.OccurredAt)
            .ToListAsync();

        // Get participants for lookup
        var participants = await _context.RoomParticipants
            .Where(p => p.RoomId == roomId)
            .ToDictionaryAsync(p => p.ParticipantId, p => p.DisplayName);

        // Get movies for lookup
        var movieIds = actions.Where(a => a.TargetMovieId.HasValue)
            .Select(a => a.TargetMovieId!.Value)
            .Distinct()
            .ToList();

        var movies = await _context.Movies
            .Where(m => movieIds.Contains(m.MovieId))
            .ToDictionaryAsync(m => m.MovieId, m => m.Title);

        // Build CSV report
        var csv = new StringBuilder();

        // Title row
        csv.AppendLine($"Room Activity Report - {room.List.Title}");
        csv.AppendLine($"Generated: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC");
        csv.AppendLine($"Room Code: {room.RoomCode}");
        csv.AppendLine(); // Empty line

        // Header row (multiple columns)
        csv.AppendLine("Timestamp,Action Type,Initiated By,Target Participant,Target Movie,Metadata");

        // Data rows
        foreach (var action in actions)
        {
            var timestamp = action.OccurredAt.ToString("yyyy-MM-dd HH:mm:ss");
            var actionType = EscapeCsv(action.ActionType);
            var initiatedBy = action.InitiatedBy.HasValue && participants.ContainsKey(action.InitiatedBy.Value)
                ? EscapeCsv(participants[action.InitiatedBy.Value])
                : "System";
            var targetParticipant = action.TargetParticipantId.HasValue && participants.ContainsKey(action.TargetParticipantId.Value)
                ? EscapeCsv(participants[action.TargetParticipantId.Value])
                : "";
            var targetMovie = action.TargetMovieId.HasValue && movies.ContainsKey(action.TargetMovieId.Value)
                ? EscapeCsv(movies[action.TargetMovieId.Value])
                : "";
            var metadata = EscapeCsv(action.Metadata ?? "");

            csv.AppendLine($"{timestamp},{actionType},{initiatedBy},{targetParticipant},{targetMovie},{metadata}");
        }

        // Summary section
        csv.AppendLine();
        csv.AppendLine("Summary Statistics");
        csv.AppendLine($"Total Actions,{actions.Count}");
        csv.AppendLine($"Unique Participants,{participants.Count}");
        csv.AppendLine($"Room Created,{room.CreatedAt:yyyy-MM-dd HH:mm:ss}");
        csv.AppendLine($"Last Activity,{room.LastActivityAt:yyyy-MM-dd HH:mm:ss}");

        // Action type breakdown
        var actionBreakdown = actions.GroupBy(a => a.ActionType)
            .OrderByDescending(g => g.Count())
            .ToList();

        csv.AppendLine();
        csv.AppendLine("Action Type Breakdown");
        csv.AppendLine("Action Type,Count");
        foreach (var group in actionBreakdown)
        {
            csv.AppendLine($"{EscapeCsv(group.Key)},{group.Count()}");
        }

        return Encoding.UTF8.GetBytes(csv.ToString());
    }

    private static string EscapeCsv(string value)
    {
        if (string.IsNullOrEmpty(value))
            return "";

        // If contains comma, newline, or quote, wrap in quotes and escape internal quotes
        if (value.Contains(',') || value.Contains('\n') || value.Contains('"'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }

        return value;
    }
}
