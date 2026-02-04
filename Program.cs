using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MoviePickerApp.Components;
using MoviePickerApp.Data;
using MoviePickerApp.Hubs;
using MoviePickerApp.Infrastructure;
using MoviePickerApp.Models;
using MoviePickerApp.Services;

var builder = WebApplication.CreateBuilder(args);

// Configure file logging with timestamps
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

// Create logs directory if it doesn't exist
var logsDir = Path.Combine(Directory.GetCurrentDirectory(), "Logs");
Directory.CreateDirectory(logsDir);

var logFilePath = Path.Combine(logsDir, $"app-{DateTime.Now:yyyyMMdd-HHmmss}.log");
builder.Logging.AddFile(logFilePath);

// Add database context and Identity - skip in test environment (tests will configure their own)
if (builder.Environment.EnvironmentName != "Test")
{
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") 
        ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
    builder.Services.AddDbContext<ApplicationDbContext>(options =>
        options.UseSqlite(connectionString)); // Using SQLite for development
    
    // Add ASP.NET Core Identity
    builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        // Password settings (can be adjusted)
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequiredLength = 6;
        
        // User settings
        options.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders()
    .AddClaimsPrincipalFactory<CustomUserClaimsPrincipalFactory>();
    
    // Add authentication and authorization services
    builder.Services.AddCascadingAuthenticationState();
}

// Register authorization handler that bypasses auth in Test environment
builder.Services.AddAuthorization();
builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, TestEnvironmentAuthorizationHandler>();

// Register application services
builder.Services.AddScoped<IMovieListService, MovieListService>();
builder.Services.AddScoped<IMovieService, TmdbMovieService>(); // Use real TMDB API
// For testing without API key: builder.Services.AddScoped<IMovieService, MockTmdbMovieService>();
builder.Services.AddHttpClient<TmdbMovieService>(); // For when we switch to real TMDB

// Register voting room services
builder.Services.AddScoped<IRoomService, RoomService>();
builder.Services.AddSingleton<IRoomConnectionService, RoomConnectionService>();
builder.Services.AddSingleton<IRoomNotificationService, RoomNotificationService>();
builder.Services.AddSingleton<IRouletteAnimationService, RouletteAnimationService>();
builder.Services.AddScoped<IRoomContextBridge, RoomContextBridge>();
builder.Services.AddScoped<IDisplayNameService, DisplayNameService>();
builder.Services.AddScoped<IGuestIdentityService, GuestIdentityService>();
builder.Services.AddScoped<IReportService, ReportService>();

// Add SignalR for real-time voting room synchronization
builder.Services.AddSignalR();

// Add controller services for API endpoints
builder.Services.AddControllers();

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Configure Blazor Server circuit options to prevent blocking on page refresh
builder.Services.Configure<Microsoft.AspNetCore.Components.Server.CircuitOptions>(options =>
{
    options.DisconnectedCircuitRetentionPeriod = TimeSpan.FromSeconds(3); // Default is 3 minutes!
    options.DisconnectedCircuitMaxRetained = 100;
    options.JSInteropDefaultCallTimeout = TimeSpan.FromSeconds(60);
});

// Add HTTP context accessor for redirects
builder.Services.AddHttpContextAccessor();

var app = builder.Build();

// Auto-apply migrations in development (creates database if it doesn't exist)
if (app.Environment.IsDevelopment())
{
    using (var scope = app.Services.CreateScope())
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        dbContext.Database.Migrate();
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

// Add authentication and authorization middleware
app.UseAuthentication();
app.UseAuthorization();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

// Map API controllers
app.MapControllers();

// Map SignalR hub endpoint
app.MapHub<VotingRoomHub>("/votingRoomHub");

app.Run();

// Make Program class accessible to tests
public partial class Program { }
