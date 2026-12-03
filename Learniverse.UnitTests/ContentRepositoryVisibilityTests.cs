using Learniverse.Domain.Entities;
using Learniverse.Domain.Enum;
using Learniverse.Domain.Enums;
using Learniverse.Persistence.Context;
using Learniverse.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Learniverse.UnitTests;

public sealed class ContentRepositoryVisibilityTests
{
    [Fact]
    public async Task GetAllSectionsAsync_StudentSeesPublishedAndEnrolledArchivedSections()
    {
        await using var connection = new SqliteConnection(
            "Data Source=:memory:;Foreign Keys=False");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var publishedCourse = CreateCourse(
            "Published", "instructor-1", CourseStatus.Published, false);
        var draftCourse = CreateCourse(
            "Draft", "instructor-2", CourseStatus.Draft, false);
        var enrolledArchivedCourse = CreateCourse(
            "Archived enrolled", "instructor-3", CourseStatus.Archived, false);
        var cancelledArchivedCourse = CreateCourse(
            "Archived cancelled", "instructor-4", CourseStatus.Archived, false);

        context.Courses.AddRange(
            publishedCourse,
            draftCourse,
            enrolledArchivedCourse,
            cancelledArchivedCourse);
        await context.SaveChangesAsync();

        context.Enrollments.Add(Enrollment.Create(
            "student-1", enrolledArchivedCourse.Id));
        var cancelledEnrollment = Enrollment.Create(
            "student-1", cancelledArchivedCourse.Id);
        cancelledEnrollment.Cancel();
        context.Enrollments.Add(cancelledEnrollment);
        await context.SaveChangesAsync();

        var repository = new SectionRepository(context);
        var result = await repository.GetAllAsync(
            isAdmin: false,
            instructorId: "student-1",
            CancellationToken.None);

        var sectionIds = result.Select(section => section.Id).ToArray();
        Assert.Contains(publishedCourse.Sections.Single().Id, sectionIds);
        Assert.Contains(enrolledArchivedCourse.Sections.Single().Id, sectionIds);
        Assert.DoesNotContain(draftCourse.Sections.Single().Id, sectionIds);
        Assert.DoesNotContain(cancelledArchivedCourse.Sections.Single().Id, sectionIds);
    }

    [Fact]
    public async Task GetAllLessonsAsync_PublicUserSeesOnlyPublishedPreviewLessons()
    {
        await using var connection = new SqliteConnection(
            "Data Source=:memory:;Foreign Keys=False");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var publishedCourse = CreateCourse(
            "Published", "instructor-1", CourseStatus.Published,
            new[] { true, false });
        var draftCourse = CreateCourse(
            "Draft", "instructor-2", CourseStatus.Draft, true);
        var archivedCourse = CreateCourse(
            "Archived", "instructor-3", CourseStatus.Archived, true);

        context.Courses.AddRange(publishedCourse, draftCourse, archivedCourse);
        await context.SaveChangesAsync();

        var repository = new LessonRepository(context);
        var result = await repository.GetAllAsync(
            isAdmin: false,
            instructorId: null,
            CancellationToken.None);

        var lessonIds = result.Select(lesson => lesson.Id).ToArray();
        var publishedLessons = publishedCourse.Sections.Single().Lessons.ToArray();
        Assert.Contains(publishedLessons.Single(lesson => lesson.IsPreview).Id, lessonIds);
        Assert.DoesNotContain(publishedLessons.Single(lesson => !lesson.IsPreview).Id, lessonIds);
        Assert.DoesNotContain(
            draftCourse.Sections.Single().Lessons.Single().Id, lessonIds);
        Assert.DoesNotContain(
            archivedCourse.Sections.Single().Lessons.Single().Id, lessonIds);
    }

    private static Course CreateCourse(
        string title,
        string instructorId,
        CourseStatus status,
        params bool[] isPreview)
    {
        var course = Course.Create(
            title,
            "Course description",
            100m,
            instructorId,
            Guid.NewGuid());
        var section = course.AddSection("Section 1", "Description", 1);

        for (var index = 0; index < isPreview.Length; index++)
        {
            section.AddLesson(
                $"Lesson {index + 1}",
                "Lesson description",
                index + 1,
                ContentType.Video,
                isPreview[index]);
        }

        if (status == CourseStatus.Published)
            course.ChangeStatus(CourseStatus.Published);
        else if (status == CourseStatus.Archived)
            course.ChangeStatus(CourseStatus.Archived);

        return course;
    }
}
