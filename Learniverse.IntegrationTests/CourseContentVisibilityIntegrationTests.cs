using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Learniverse.Domain.Entities;
using Learniverse.Domain.Enum;
using Learniverse.Domain.Enums;
using Learniverse.Infrastructure.Authentication;
using Learniverse.Persistence.Context;
using Learniverse.Persistence.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Learniverse.IntegrationTests;

public sealed class CourseContentVisibilityIntegrationTests
    : IClassFixture<CourseContentIntegrationFixture>
{
    private const string TestSigningKey =
        "Learniverse_Integration_Test_Signing_Key_123!";

    private readonly CourseContentIntegrationFixture _fixture;

    public CourseContentVisibilityIntegrationTests(
        CourseContentIntegrationFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task PublishedCourse_IsPublicButFullLessonsRequireEnrollment()
    {
        Assert.Equal(
            HttpStatusCode.OK,
            await GetStatusAsync($"/api/courses/{_fixture.Published.CourseId}"));

        await AssertArrayContainsIdAsync(
            $"/api/courses/{_fixture.Published.CourseId}/sections",
            _fixture.Published.SectionId);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            await GetStatusAsync(
                $"/api/courses/{_fixture.Published.CourseId}/lessons"));

        Assert.Equal(
            HttpStatusCode.Forbidden,
            await GetStatusAsync(
                $"/api/courses/{_fixture.Published.CourseId}/lessons",
                _fixture.OutsiderId));

        Assert.Equal(
            HttpStatusCode.Forbidden,
            await GetStatusAsync(
                $"/api/courses/{_fixture.Published.CourseId}/lessons/{_fixture.Published.LessonId}",
                _fixture.OutsiderId));

        Assert.Equal(
            HttpStatusCode.OK,
            await GetStatusAsync(
                $"/api/courses/{_fixture.Published.CourseId}/lessons",
                _fixture.ActiveStudentId));

        Assert.Equal(
            HttpStatusCode.OK,
            await GetStatusAsync(
                $"/api/courses/{_fixture.Published.CourseId}/lessons/{_fixture.Published.LessonId}",
                _fixture.ActiveStudentId));
    }

    [Fact]
    public async Task DraftCourse_EnrollmentDoesNotGrantAccessButOwnerCanReadContent()
    {
        Assert.Equal(
            HttpStatusCode.NotFound,
            await GetStatusAsync($"/api/courses/{_fixture.Draft.CourseId}"));

        Assert.Equal(
            HttpStatusCode.NotFound,
            await GetStatusAsync(
                $"/api/courses/{_fixture.Draft.CourseId}/sections"));

        Assert.Equal(
            HttpStatusCode.NotFound,
            await GetStatusAsync(
                $"/api/courses/{_fixture.Draft.CourseId}/lessons",
                _fixture.ActiveStudentId));

        Assert.Equal(
            HttpStatusCode.NotFound,
            await GetStatusAsync(
                $"/api/courses/{_fixture.Draft.CourseId}/lessons/{_fixture.Draft.LessonId}",
                _fixture.ActiveStudentId));

        Assert.Equal(
            HttpStatusCode.OK,
            await GetStatusAsync(
                $"/api/courses/{_fixture.Draft.CourseId}",
                _fixture.OwnerId));

        await AssertArrayContainsIdAsync(
            $"/api/courses/{_fixture.Draft.CourseId}/sections",
            _fixture.Draft.SectionId,
            _fixture.OwnerId);

        Assert.Equal(
            HttpStatusCode.OK,
            await GetStatusAsync(
                $"/api/courses/{_fixture.Draft.CourseId}/lessons",
                _fixture.OwnerId));

        Assert.Equal(
            HttpStatusCode.OK,
            await GetStatusAsync(
                $"/api/courses/{_fixture.Draft.CourseId}/lessons/{_fixture.Draft.LessonId}",
                _fixture.OwnerId));
    }

    [Fact]
    public async Task ArchivedCourse_AllowsActiveOrCompletedStudentsAndOwnerOrAdmin()
    {
        var coursePath = $"/api/courses/{_fixture.Archived.CourseId}";
        var sectionsPath = $"{coursePath}/sections";
        var lessonsPath = $"{coursePath}/lessons";
        var lessonPath = $"{lessonsPath}/{_fixture.Archived.LessonId}";

        foreach (var userId in new[]
                 {
                     _fixture.OutsiderId,
                     _fixture.CancelledStudentId
                 })
        {
            Assert.Equal(
                HttpStatusCode.NotFound,
                await GetStatusAsync(coursePath, userId));
            Assert.Equal(
                HttpStatusCode.NotFound,
                await GetStatusAsync(sectionsPath, userId));
            Assert.Equal(
                HttpStatusCode.NotFound,
                await GetStatusAsync(lessonsPath, userId));
            Assert.Equal(
                HttpStatusCode.NotFound,
                await GetStatusAsync(lessonPath, userId));
        }

        foreach (var userId in new[]
                 {
                     _fixture.ActiveStudentId,
                     _fixture.CompletedStudentId,
                     _fixture.OwnerId
                 })
        {
            Assert.Equal(
                HttpStatusCode.OK,
                await GetStatusAsync(coursePath, userId));
            Assert.Equal(
                HttpStatusCode.OK,
                await GetStatusAsync(sectionsPath, userId));
            Assert.Equal(
                HttpStatusCode.OK,
                await GetStatusAsync(lessonsPath, userId));
            Assert.Equal(
                HttpStatusCode.OK,
                await GetStatusAsync(lessonPath, userId));
        }

        Assert.Equal(
            HttpStatusCode.OK,
            await GetStatusAsync(coursePath, "integration-admin", "Admin"));
        Assert.Equal(
            HttpStatusCode.OK,
            await GetStatusAsync(sectionsPath, "integration-admin", "Admin"));
        Assert.Equal(
            HttpStatusCode.OK,
            await GetStatusAsync(lessonsPath, "integration-admin", "Admin"));
        Assert.Equal(
            HttpStatusCode.OK,
            await GetStatusAsync(lessonPath, "integration-admin", "Admin"));
    }

    private async Task<HttpStatusCode> GetStatusAsync(
        string path,
        string? userId = null,
        string? role = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);

        if (userId is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                CreateToken(userId, role));
        }

        using var response = await _fixture.Client.SendAsync(request);
        return response.StatusCode;
    }

    private async Task AssertArrayContainsIdAsync(
        string path,
        Guid expectedId,
        string? userId = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);

        if (userId is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                CreateToken(userId));
        }

        using var response = await _fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.Equal(JsonValueKind.Array, json.RootElement.ValueKind);
        Assert.Contains(
            json.RootElement.EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == expectedId);
    }

    private static string CreateToken(string userId, string? role = null)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId)
        };

        if (role is not null)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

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

public sealed class CourseContentIntegrationFixture : IAsyncLifetime
{
    private readonly ApiIntegrationTestFactory _factory = new();

    public HttpClient Client { get; private set; } = null!;

    public string OwnerId { get; private set; } = string.Empty;

    public string ActiveStudentId { get; private set; } = string.Empty;

    public string CompletedStudentId { get; private set; } = string.Empty;

    public string CancelledStudentId { get; private set; } = string.Empty;

    public string OutsiderId { get; private set; } = string.Empty;

    public CourseContentCase Published { get; private set; } = null!;

    public CourseContentCase Draft { get; private set; } = null!;

    public CourseContentCase Archived { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _factory.WaitForSqlServerAsync();
        Client = _factory.CreateClient();

        await using var scope = _factory.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();
        var context = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        OwnerId = $"owner-{Guid.NewGuid():N}";
        ActiveStudentId = await CreateUserAsync(userManager);
        CompletedStudentId = await CreateUserAsync(userManager);
        CancelledStudentId = await CreateUserAsync(userManager);
        OutsiderId = await CreateUserAsync(userManager);

        var category = Category.Create($"Integration-{Guid.NewGuid():N}");
        context.Categories.Add(category);

        Published = AddCourse(
            context,
            category.Id,
            OwnerId,
            CourseStatus.Published);
        Draft = AddCourse(
            context,
            category.Id,
            OwnerId,
            CourseStatus.Draft);
        Archived = AddCourse(
            context,
            category.Id,
            OwnerId,
            CourseStatus.Archived);

        await context.SaveChangesAsync();

        context.Enrollments.AddRange(
            Enrollment.Create(ActiveStudentId, Published.CourseId),
            Enrollment.Create(ActiveStudentId, Draft.CourseId),
            Enrollment.Create(ActiveStudentId, Archived.CourseId),
            CreateCompletedEnrollment(CompletedStudentId, Archived.CourseId),
            CreateCancelledEnrollment(CancelledStudentId, Archived.CourseId));

        await context.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        Client.Dispose();
        await _factory.DisposeAsync();
    }

    private static async Task<string> CreateUserAsync(
        UserManager<ApplicationUser> userManager)
    {
        var email = $"integration-{Guid.NewGuid():N}@learniverse.invalid";
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = "Integration Test User"
        };

        var result = await userManager.CreateAsync(user);

        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "Could not create an integration-test user: " +
                string.Join(", ", result.Errors.Select(error => error.Code)));
        }

        return user.Id;
    }

    private static CourseContentCase AddCourse(
        AppDbContext context,
        Guid categoryId,
        string ownerId,
        CourseStatus status)
    {
        var course = Course.Create(
            $"Integration {status} {Guid.NewGuid():N}",
            "Integration test course description",
            50m,
            ownerId,
            categoryId);

        var section = course.AddSection(
            "Integration test section",
            "Integration test section description",
            1);

        var lesson = section.AddLesson(
            "Integration test lesson",
            "Integration test lesson description",
            1,
            ContentType.Video);

        if (status == CourseStatus.Published)
        {
            course.Publish();
        }
        else if (status == CourseStatus.Archived)
        {
            course.Archive();
        }

        context.Courses.Add(course);

        return new CourseContentCase(course.Id, section.Id, lesson.Id);
    }

    private static Enrollment CreateCompletedEnrollment(
        string studentId,
        Guid courseId)
    {
        var enrollment = Enrollment.Create(studentId, courseId);
        enrollment.Complete();
        return enrollment;
    }

    private static Enrollment CreateCancelledEnrollment(
        string studentId,
        Guid courseId)
    {
        var enrollment = Enrollment.Create(studentId, courseId);
        enrollment.Cancel();
        return enrollment;
    }
}

public sealed record CourseContentCase(
    Guid CourseId,
    Guid SectionId,
    Guid LessonId);
