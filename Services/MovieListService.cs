using Microsoft.EntityFrameworkCore;
using MoviePickerApp.Data;
using MoviePickerApp.Models;

namespace MoviePickerApp.Services;

/// <summary>
/// Service for managing movie lists and movies within lists
/// </summary>
public class MovieListService : IMovieListService
{
    private readonly ApplicationDbContext _context;

    public MovieListService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<MovieList?> GetByIdAsync(Guid listId)
    {
        return await _context.MovieLists
            .Include(l => l.Owner)
            .FirstOrDefaultAsync(l => l.ListId == listId);
    }

    public async Task<List<MovieList>> GetAllForUserAsync(string userId)
    {
        return await _context.MovieLists
            .Where(l => l.OwnerId == userId)
            .OrderByDescending(l => l.CreatedAt)
            .ToListAsync();
    }

    public async Task<MovieList> CreateAsync(string userId, string title, string? description = null)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Title cannot be empty", nameof(title));
        }

        var movieList = new MovieList
        {
            OwnerId = userId,
            Title = title,
            Description = description
        };

        _context.MovieLists.Add(movieList);
        await _context.SaveChangesAsync();

        return movieList;
    }

    public async Task<bool> UpdateAsync(Guid listId, string title, string? description)
    {
        var movieList = await _context.MovieLists.FindAsync(listId);
        if (movieList == null)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Title cannot be empty", nameof(title));
        }

        movieList.Title = title;
        movieList.Description = description;

        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(Guid listId)
    {
        var movieList = await _context.MovieLists.FindAsync(listId);
        if (movieList == null)
        {
            return false;
        }

        _context.MovieLists.Remove(movieList);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> AddMovieAsync(Guid listId, Guid movieId)
    {
        // Check if list and movie exist
        var list = await _context.MovieLists.FindAsync(listId);
        var movie = await _context.Movies.FindAsync(movieId);

        if (list == null || movie == null)
        {
            return false;
        }

        // Check if already exists
        var exists = await _context.MovieListItems
            .AnyAsync(mli => mli.MovieListId == listId && mli.MovieId == movieId);

        if (exists)
        {
            return false; // Already in list
        }

        var movieListItem = new MovieListItem
        {
            MovieListId = listId,
            MovieId = movieId,
            AddedAt = DateTime.UtcNow
        };

        _context.MovieListItems.Add(movieListItem);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<Movie> AddMovieFromExternalAsync(Guid listId, string externalId, string title, string? description = null, string? posterUrl = null, int? releaseYear = null, string? tagline = null, int? runtime = null, double? voteAverage = null, string? genres = null, string? imdbId = null)
    {
        // Debug log
        Console.WriteLine($"MovieListService.AddMovieFromExternalAsync: movie='{title}', year={releaseYear}");
        
        // Check if list exists
        var list = await _context.MovieLists.FindAsync(listId);
        if (list == null)
        {
            throw new ArgumentException("List not found", nameof(listId));
        }

        // Check if movie with this external ID already exists
        var existingMovie = await _context.Movies
            .FirstOrDefaultAsync(m => m.ExternalMovieId == externalId);

        Movie movie;
        if (existingMovie != null)
        {
            movie = existingMovie;
            Console.WriteLine($"MovieListService: Found existing movie, current year={movie.ReleaseYear}");
            
            // Update fields if missing (for older movies saved before these fields existed)
            bool updated = false;
            if (!movie.ReleaseYear.HasValue && releaseYear.HasValue)
            {
                Console.WriteLine($"MovieListService: Updating year from NULL to {releaseYear}");
                movie.ReleaseYear = releaseYear;
                updated = true;
            }
            if (string.IsNullOrEmpty(movie.Tagline) && !string.IsNullOrEmpty(tagline))
            {
                movie.Tagline = tagline;
                updated = true;
            }
            if (!movie.Runtime.HasValue && runtime.HasValue)
            {
                movie.Runtime = runtime;
                updated = true;
            }
            if (!movie.VoteAverage.HasValue && voteAverage.HasValue)
            {
                movie.VoteAverage = voteAverage;
                updated = true;
            }
            if (string.IsNullOrEmpty(movie.Genres) && !string.IsNullOrEmpty(genres))
            {
                movie.Genres = genres;
                updated = true;
            }
            if (string.IsNullOrEmpty(movie.ImdbId) && !string.IsNullOrEmpty(imdbId))
            {
                movie.ImdbId = imdbId;
                updated = true;
            }
            
            if (updated)
            {
                await _context.SaveChangesAsync();
            }
        }
        else
        {
            Console.WriteLine($"MovieListService: Creating new movie with year={releaseYear}");
            // Create new movie
            movie = new Movie
            {
                Title = title,
                Description = description,
                PreviewImageUrl = posterUrl,
                ExternalMovieId = externalId,
                ReleaseYear = releaseYear,
                Tagline = tagline,
                Runtime = runtime,
                VoteAverage = voteAverage,
                Genres = genres,
                ImdbId = imdbId,
                AddedAt = DateTime.UtcNow
            };

            _context.Movies.Add(movie);
            await _context.SaveChangesAsync();
        }

        // Check if already in list
        var exists = await _context.MovieListItems
            .AnyAsync(mli => mli.MovieListId == listId && mli.MovieId == movie.MovieId);

        if (!exists)
        {
            var movieListItem = new MovieListItem
            {
                MovieListId = listId,
                MovieId = movie.MovieId,
                AddedAt = DateTime.UtcNow
            };

            _context.MovieListItems.Add(movieListItem);
            await _context.SaveChangesAsync();
        }

        return movie;
    }

    public async Task<bool> RemoveMovieAsync(Guid listId, Guid movieId)
    {
        var movieListItem = await _context.MovieListItems
            .FirstOrDefaultAsync(mli => mli.MovieListId == listId && mli.MovieId == movieId);

        if (movieListItem == null)
        {
            return false;
        }

        _context.MovieListItems.Remove(movieListItem);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<List<Movie>> GetMoviesInListAsync(Guid listId)
    {
        return await _context.MovieListItems
            .Where(mli => mli.MovieListId == listId)
            .Include(mli => mli.Movie)
            .OrderBy(mli => mli.AddedAt)
            .Select(mli => mli.Movie)
            .ToListAsync();
    }
}
