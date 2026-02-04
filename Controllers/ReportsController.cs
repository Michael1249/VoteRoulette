using Microsoft.AspNetCore.Mvc;
using MoviePickerApp.Services;

namespace MoviePickerApp.Controllers;

/// <summary>
/// API controller for generating and downloading reports.
/// Task 3 requirement: Reports with multiple columns, rows, date-time stamps, and title.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class ReportsController : ControllerBase
{
    private readonly IReportService _reportService;
    private readonly ILogger<ReportsController> _logger;

    public ReportsController(IReportService reportService, ILogger<ReportsController> logger)
    {
        _reportService = reportService;
        _logger = logger;
    }

    /// <summary>
    /// Download room activity report as CSV file.
    /// </summary>
    [HttpGet("room-activity/{roomId}")]
    public async Task<IActionResult> DownloadRoomActivityReport(Guid roomId)
    {
        try
        {
            var reportBytes = await _reportService.GenerateRoomActivityReportAsync(roomId);
            var fileName = $"RoomActivity_{roomId}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv";

            _logger.LogInformation("Generated room activity report for room {RoomId}", roomId);

            return File(reportBytes, "text/csv", fileName);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Failed to generate report for room {RoomId}", roomId);
            return NotFound(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating report for room {RoomId}", roomId);
            return StatusCode(500, new { error = "Internal server error" });
        }
    }
}
