using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Learniverse.Application.Common.Constants;
using Learniverse.Application.Interfaces.Common;
using Learniverse.Domain.Entities;
using Learniverse.Domain.Enums;
using Learniverse.Persistence.Context;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Learniverse.IntegrationTests;

public sealed class CoursesCacheIntegrationTests : IAsyncLifetime
{
    private const string TagVersionKeyPrefix = "cache:tag-version:";
    private const string TestSigningKey =
        "Learniverse_Integration_Test_Signing_Key_123!";

    private readonly ApiIntegrationTestFactory _factory = new();
    private HttpClient _client = null!;
    private Guid _courseId;
    private string _courseTitle = string.Empty;

    public async Task InitializeAsync()
    {
        await _factory.WaitForSqlServerAsync();
        _client = _factory.CreateClient();

        await using var scope = _factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var category = Category.Create($"Cache-Integration-{Guid.NewGuid():N}");
        var course = Course.Create(
            $"Cache-Integration-{Guid.NewGuid():N}",
            "Course created by the cache integration test",
            25m,
            "integration-admin",
            category.Id);
        var secondCourse = Course.Create(
            $"Cache-Integration-{Guid.NewGuid():N}",
            "Second course created by the cache integration test",
            35m,
            "integration-admin",
            category.Id);

        course.AddSection(
            "Cache test section",
            "Section required to publish the course",
            1);
        course.Publish();
        secondCourse.AddSection(
            "Second cache test section",
            "Section required to publish the second course",
            1);
        secondCourse.Publish();

        context.Categories.Add(category);
        context.Courses.AddRange(course, secondCourse);
        await context.SaveChangesAsync();

        _courseId = course.Id;
        _courseTitle = course.Title;

        await scope.ServiceProvider
            .GetRequiredService<ICacheService>()
            .InvalidateTagAsync(
                CourseCacheKeys.PublicListTag,
                CancellationToken.None);
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task PublicCourseList_PaginatesAndCourseUpdateInvalidatesRedisCache()
    {
        using var firstPageResponse = await _client.GetAsync(
            "/api/courses?pageNumber=1&pageSize=1");
        using var secondPageResponse = await _client.GetAsync(
            "/api/courses?pageNumber=2&pageSize=1");

        Assert.Equal(HttpStatusCode.OK, firstPageResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, secondPageResponse.StatusCode);

        using var firstPage = JsonDocument.Parse(
            await firstPageResponse.Content.ReadAsStringAsync());
        using var secondPage = JsonDocument.Parse(
            await secondPageResponse.Content.ReadAsStringAsync());

        Assert.Equal(1, firstPage.RootElement.GetProperty("pageNumber").GetInt32());
        Assert.Equal(1, firstPage.RootElement.GetProperty("pageSize").GetInt32());
        Assert.Equal(2, secondPage.RootElement.GetProperty("pageNumber").GetInt32());
        Assert.Equal(1, secondPage.RootElement.GetProperty("pageSize").GetInt32());
        Assert.NotEqual(
            firstPage.RootElement.GetProperty("items")[0].GetProperty("id").GetGuid(),
            secondPage.RootElement.GetProperty("items")[0].GetProperty("id").GetGuid());

        const int cachedPageSize = 50;
        var cachedListPath = $"/api/courses?pageNumber=1&pageSize={cachedPageSize}";
        using var cachedListResponse = await _client.GetAsync(cachedListPath);
        Assert.Equal(HttpStatusCode.OK, cachedListResponse.StatusCode);

        using var cachedList = JsonDocument.Parse(
            await cachedListResponse.Content.ReadAsStringAsync());
        Assert.Contains(
            cachedList.RootElement.GetProperty("items").EnumerateArray(),
            course => course.GetProperty("id").GetGuid() == _courseId);

        var distributedCache = _factory.Services
            .GetRequiredService<IDistributedCache>();
        var initialTagVersion = await distributedCache.GetStringAsync(
            $"{TagVersionKeyPrefix}{CourseCacheKeys.PublicListTag}");
        Assert.False(string.IsNullOrWhiteSpace(initialTagVersion));

        using var updateRequest = new HttpRequestMessage(
            HttpMethod.Put,
            $"/api/courses/{_courseId}");
        updateRequest.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateAdminToken());
        updateRequest.Content = JsonContent.Create(new
        {
            id = _courseId,
            title = _courseTitle,
            description = "Updated by the cache integration test",
            price = 75m,
            status = CourseStatus.Published
        });

        using var updateResponse = await _client.SendAsync(updateRequest);
        Assert.Equal(HttpStatusCode.NoContent, updateResponse.StatusCode);

        var updatedTagVersion = await distributedCache.GetStringAsync(
            $"{TagVersionKeyPrefix}{CourseCacheKeys.PublicListTag}");
        Assert.NotEqual(initialTagVersion, updatedTagVersion);

        using var refreshedListResponse = await _client.GetAsync(cachedListPath);
        Assert.Equal(HttpStatusCode.OK, refreshedListResponse.StatusCode);

        using var refreshedList = JsonDocument.Parse(
            await refreshedListResponse.Content.ReadAsStringAsync());
        var updatedCourse = Assert.Single(
            refreshedList.RootElement.GetProperty("items").EnumerateArray(),
            course => course.GetProperty("id").GetGuid() == _courseId);
        Assert.Equal(75m, updatedCourse.GetProperty("price").GetDecimal());
    }

    private static string CreateAdminToken()
    {
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, "integration-admin"),
            new Claim(ClaimTypes.Role, "Admin")
        };
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSigningKey)),
            SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: "learniverse-integration-tests",
            audience: "learniverse-integration-tests",
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
