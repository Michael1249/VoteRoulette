using Xunit;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;

namespace MoviePickerApp.Tests;

public class PageNavigationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;

    public PageNavigationTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    [Fact]
    public async Task HomePage_Should_Load_Successfully()
    {
        // Act
        var response = await _client.GetAsync("/");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("VoteRoulette");
        content.Should().Contain("Collections"); // Updated: room code input removed
    }

    [Fact]
    public async Task BrowseMoviesPage_Should_Load_Successfully()
    {
        // Act
        var response = await _client.GetAsync("/movies/browse");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("Browse Movies");
    }

    [Fact]
    public async Task CreateRoomPage_Should_Load_Successfully()
    {
        // Act
        var response = await _client.GetAsync("/room/create");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("Movie Collections"); // Updated: title changed
        content.Should().Contain("Choose a collection to start voting");
    }

    [Fact]
    public async Task JoinRoomPage_Should_Load_Successfully()
    {
        // Act
        var response = await _client.GetAsync("/room/join");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("Under Construction");
        content.Should().Contain("Join Room");
    }

    [Fact]
    public async Task BrowseMoviesPage_Should_Show_Search_Interface_For_Guest()
    {
        // Act
        var response = await _client.GetAsync("/movies/browse");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("Search Movies");
        content.Should().Contain("Find movies from TMDB and save them to your collections");
    }

    [Fact]
    public async Task HomePage_Should_Have_Collections_And_BrowseMovies_Links()
    {
        // Act
        var response = await _client.GetAsync("/");
        var content = await response.Content.ReadAsStringAsync();

        // Assert - room code input removed, now has Collections and Browse Movies cards
        content.Should().Contain("/room/create");
        content.Should().Contain("/movies/browse");
        content.Should().Contain("Collections");
        content.Should().Contain("Browse Movies");
    }

    [Fact]
    public async Task HomePage_Should_Have_VoteRoulette_Branding()
    {
        // Act
        var response = await _client.GetAsync("/");
        var content = await response.Content.ReadAsStringAsync();

        // Assert
        content.Should().Contain("VoteRoulette");
        content.Should().Contain("Group Movie Selection Made Easy");
    }
}
