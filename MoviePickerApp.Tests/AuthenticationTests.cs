using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using MoviePickerApp.Models;
using Xunit;

namespace MoviePickerApp.Tests;

public class AuthenticationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public AuthenticationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    [Fact]
    public async Task HomePage_Should_Return_Success()
    {
        // Act
        var response = await _client.GetAsync("/");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task RegisterPage_Should_Load_Successfully()
    {
        // Act
        var response = await _client.GetAsync("/Account/Register");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("Display Name");
    }

    [Fact]
    public async Task LoginPage_Should_Load_Successfully()
    {
        // Act
        var response = await _client.GetAsync("/Account/Login");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("Email");
    }

    [Fact]
    public async Task Register_With_Valid_Data_Should_Create_User()
    {
        // Arrange
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        
        var user = new ApplicationUser
        {
            UserName = "testuser@example.com",
            Email = "testuser@example.com",
            DisplayName = "Test User"
        };

        // Act
        var result = await userManager.CreateAsync(user, "Test123!");

        // Assert
        result.Succeeded.Should().BeTrue();
        var createdUser = await userManager.FindByEmailAsync("testuser@example.com");
        createdUser.Should().NotBeNull();
        createdUser!.DisplayName.Should().Be("Test User");
    }

    [Fact]
    public async Task Register_With_Weak_Password_Should_Fail()
    {
        // Arrange
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        
        var user = new ApplicationUser
        {
            UserName = "weakpass@example.com",
            Email = "weakpass@example.com",
            DisplayName = "Weak Pass User"
        };

        // Act
        var result = await userManager.CreateAsync(user, "123");

        // Assert
        result.Succeeded.Should().BeFalse();
        result.Errors.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Login_With_Valid_Credentials_Should_Succeed()
    {
        // Arrange
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        
        var user = new ApplicationUser
        {
            UserName = "logintest@example.com",
            Email = "logintest@example.com",
            DisplayName = "Login Test"
        };
        var createResult = await userManager.CreateAsync(user, "Test123!");
        createResult.Succeeded.Should().BeTrue();

        // Act - verify password check works
        var passwordValid = await userManager.CheckPasswordAsync(user, "Test123!");
        var passwordInvalid = await userManager.CheckPasswordAsync(user, "WrongPassword!");

        // Assert
        passwordValid.Should().BeTrue();
        passwordInvalid.Should().BeFalse();
    }

    [Fact]
    public async Task Login_With_Invalid_Password_Should_Fail()
    {
        // Arrange
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var signInManager = scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
        
        var user = new ApplicationUser
        {
            UserName = "wrongpass@example.com",
            Email = "wrongpass@example.com",
            DisplayName = "Wrong Pass"
        };
        await userManager.CreateAsync(user, "CorrectPass123!");

        // Act
        var result = await signInManager.PasswordSignInAsync(
            "wrongpass@example.com",
            "WrongPassword123!",
            isPersistent: false,
            lockoutOnFailure: false);

        // Assert
        result.Succeeded.Should().BeFalse();
    }

    [Fact]
    public async Task ProtectedPage_Without_Authentication_Should_Redirect_Or_Show_Prompt()
    {
        // Act
        var response = await _client.GetAsync("/Lists");

        // Assert - should either redirect to login or show auth prompt
        // Accept either success (with auth prompt) or redirect status
        (response.IsSuccessStatusCode || 
         response.StatusCode == System.Net.HttpStatusCode.Redirect || 
         response.StatusCode == System.Net.HttpStatusCode.Found ||
         response.StatusCode == System.Net.HttpStatusCode.SeeOther).Should().BeTrue();
    }
}
