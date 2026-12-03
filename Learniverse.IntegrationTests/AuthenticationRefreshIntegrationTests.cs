using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Learniverse.Domain.Entities;
using Learniverse.Persistence.Context;
using Learniverse.Persistence.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Learniverse.IntegrationTests;

public sealed class AuthenticationRefreshIntegrationTests
    : IClassFixture<AuthenticationRefreshIntegrationFixture>
{
    private const string RefreshCookieName = "__Host-LearniverseRefreshToken";

    private readonly AuthenticationRefreshIntegrationFixture _fixture;

    public AuthenticationRefreshIntegrationTests(
        AuthenticationRefreshIntegrationFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task LoginRefreshAndLogout_RotateAndRevokeRefreshTokenCookie()
    {
        using var loginResponse = await _fixture.Client.PostAsJsonAsync(
            "/api/auth/login",
            new
            {
                identifier = _fixture.Email,
                password = _fixture.Password
            });

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        Assert.True(loginResponse.Headers.CacheControl?.NoStore);

        var loginBody = await loginResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(string.IsNullOrWhiteSpace(
            loginBody.GetProperty("accessToken").GetString()));

        var originalRefreshToken = ReadRefreshCookie(loginResponse);
        var loginCookieHeader = ReadRefreshCookieHeader(loginResponse);
        AssertCookieSecurityAttributes(loginCookieHeader);

        var tokensAfterLogin = await _fixture.ReadRefreshTokensAsync();
        var originalTokenRecord = Assert.Single(tokensAfterLogin);
        var originalTokenHash = HashToken(originalRefreshToken);
        Assert.Equal(originalTokenHash, originalTokenRecord.TokenHash);
        Assert.Null(originalTokenRecord.RevokedAtUtc);

        using var refreshResponse = await _fixture.Client.PostAsync(
            "/api/auth/refresh",
            content: null);

        Assert.Equal(HttpStatusCode.OK, refreshResponse.StatusCode);
        Assert.True(refreshResponse.Headers.CacheControl?.NoStore);

        var refreshBody = await refreshResponse.Content
            .ReadFromJsonAsync<JsonElement>();
        Assert.False(string.IsNullOrWhiteSpace(
            refreshBody.GetProperty("accessToken").GetString()));

        var rotatedRefreshToken = ReadRefreshCookie(refreshResponse);
        Assert.NotEqual(originalRefreshToken, rotatedRefreshToken);
        AssertCookieSecurityAttributes(
            ReadRefreshCookieHeader(refreshResponse));

        var tokensAfterRefresh = await _fixture.ReadRefreshTokensAsync();
        Assert.Equal(2, tokensAfterRefresh.Count);

        originalTokenRecord = Assert.Single(
            tokensAfterRefresh,
            token => token.TokenHash == originalTokenHash);
        var replacementTokenRecord = Assert.Single(
            tokensAfterRefresh,
            token => token.TokenHash == HashToken(rotatedRefreshToken));

        Assert.NotNull(originalTokenRecord.RevokedAtUtc);
        Assert.Equal(
            replacementTokenRecord.TokenHash,
            originalTokenRecord.ReplacedByTokenHash);
        Assert.Equal(
            originalTokenRecord.FamilyId,
            replacementTokenRecord.FamilyId);
        Assert.Null(replacementTokenRecord.RevokedAtUtc);

        using var logoutResponse = await _fixture.Client.PostAsync(
            "/api/auth/logout",
            content: null);

        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);
        Assert.True(logoutResponse.Headers.CacheControl?.NoStore);

        var logoutCookieHeader = ReadRefreshCookieHeader(logoutResponse);
        AssertCookieSecurityAttributes(logoutCookieHeader);
        Assert.True(logoutCookieHeader.Contains(
            "expires=",
            StringComparison.OrdinalIgnoreCase));

        var tokensAfterLogout = await _fixture.ReadRefreshTokensAsync();
        Assert.Equal(2, tokensAfterLogout.Count);
        Assert.All(
            tokensAfterLogout,
            token => Assert.NotNull(token.RevokedAtUtc));
    }

    private static void AssertCookieSecurityAttributes(string setCookieHeader)
    {
        Assert.True(setCookieHeader.Contains(
            "httponly",
            StringComparison.OrdinalIgnoreCase));
        Assert.True(setCookieHeader.Contains(
            "secure",
            StringComparison.OrdinalIgnoreCase));
        Assert.True(setCookieHeader.Contains(
            "samesite=strict",
            StringComparison.OrdinalIgnoreCase));
        Assert.True(setCookieHeader.Contains(
            "path=/",
            StringComparison.OrdinalIgnoreCase));
    }

    private static string ReadRefreshCookie(
        HttpResponseMessage response)
    {
        var cookieHeader = ReadRefreshCookieHeader(response);
        var cookiePair = cookieHeader.Split(';', 2)[0];
        var separatorIndex = cookiePair.IndexOf('=');

        Assert.True(separatorIndex > 0);
        Assert.Equal(
            RefreshCookieName,
            cookiePair[..separatorIndex]);

        return cookiePair[(separatorIndex + 1)..];
    }

    private static string ReadRefreshCookieHeader(
        HttpResponseMessage response)
    {
        Assert.True(response.Headers.TryGetValues(
            "Set-Cookie",
            out var setCookieHeaders));

        return Assert.Single(setCookieHeaders!, header =>
            header.StartsWith(
                $"{RefreshCookieName}=",
                StringComparison.Ordinal));
    }

    private static string HashToken(string token)
    {
        return Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}

public sealed class AuthenticationRefreshIntegrationFixture : IAsyncLifetime
{
    private const string TestPassword = "AuthIntegration_User_2026!";

    private readonly ApiIntegrationTestFactory _factory = new();

    public HttpClient Client { get; private set; } = null!;

    public string UserId { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public string Password => TestPassword;

    public async Task InitializeAsync()
    {
        await _factory.WaitForSqlServerAsync();
        Client = _factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                HandleCookies = true
            });

        await using var scope = _factory.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        Email = $"auth-integration-{Guid.NewGuid():N}@learniverse.invalid";
        var user = new ApplicationUser
        {
            UserName = Email,
            Email = Email,
            EmailConfirmed = true,
            FullName = "Authentication Integration Test User"
        };

        var createResult = await userManager.CreateAsync(user, TestPassword);

        if (!createResult.Succeeded)
        {
            throw new InvalidOperationException(
                "Could not create the authentication integration-test user: " +
                string.Join(", ", createResult.Errors.Select(error => error.Code)));
        }

        var roleResult = await userManager.AddToRoleAsync(user, "Student");

        if (!roleResult.Succeeded)
        {
            throw new InvalidOperationException(
                "Could not assign the Student role to the authentication test user: " +
                string.Join(", ", roleResult.Errors.Select(error => error.Code)));
        }

        UserId = user.Id;
    }

    public async Task DisposeAsync()
    {
        Client.Dispose();
        await _factory.DisposeAsync();
    }

    public async Task<IReadOnlyList<RefreshToken>> ReadRefreshTokensAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        return await context.RefreshTokens
            .AsNoTracking()
            .Where(token => token.UserId == UserId)
            .OrderBy(token => token.CreatedAtUtc)
            .ToListAsync();
    }
}
