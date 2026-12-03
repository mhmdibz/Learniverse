using Learniverse.Domain.Entities;
using Learniverse.Domain.Enum;
using Learniverse.Persistence.Context;
using Learniverse.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Learniverse.UnitTests;

public sealed class EnrollmentRepositoryTests
{
    [Fact]
    public async Task AddAsync_AddsEnrollmentToDatabase()
    {
        await using var connection = new SqliteConnection(
            "Data Source=:memory:;Foreign Keys=False");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var enrollment = Enrollment.Create("student-1", Guid.NewGuid());
        var repository = new EnrollmentRepository(context);

        await repository.AddAsync(enrollment, CancellationToken.None);
        await context.SaveChangesAsync();

        var persistedEnrollment = await context.Enrollments
            .AsNoTracking()
            .SingleAsync(item => item.Id == enrollment.Id);

        Assert.Equal(enrollment.StudentId, persistedEnrollment.StudentId);
        Assert.Equal(enrollment.CourseId, persistedEnrollment.CourseId);
        Assert.Equal(EnrollmentStatus.Active, persistedEnrollment.Status);
    }

    [Theory]
    [InlineData(EnrollmentStatus.Active, true)]
    [InlineData(EnrollmentStatus.Completed, true)]
    [InlineData(EnrollmentStatus.Cancelled, false)]
    public async Task HasAccessAsync_OnlyActiveOrCompletedEnrollmentGrantsAccess(
        EnrollmentStatus status,
        bool expectedAccess)
    {
        await using var connection = new SqliteConnection(
            "Data Source=:memory:;Foreign Keys=False");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var studentId = "student-1";
        var courseId = Guid.NewGuid();
        var enrollment = Enrollment.Create(studentId, courseId);

        if (status == EnrollmentStatus.Completed)
            enrollment.Complete();
        else if (status == EnrollmentStatus.Cancelled)
            enrollment.Cancel();

        context.Enrollments.Add(enrollment);
        await context.SaveChangesAsync();

        var repository = new EnrollmentRepository(context);

        var result = await repository.HasAccessAsync(
            studentId,
            courseId,
            CancellationToken.None);

        Assert.Equal(expectedAccess, result);
    }

    [Fact]
    public async Task GetStudentEnrollmentsAsync_ReturnsActiveAndCompletedForStudentInNewestOrder()
    {
        await using var connection = new SqliteConnection(
            "Data Source=:memory:;Foreign Keys=False");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var studentId = "student-1";
        var activeCourse = CreateCourse("Active course", 100m);
        var completedCourse = CreateCourse("Completed course", 200m);
        var cancelledCourse = CreateCourse("Cancelled course", 300m);
        context.Courses.AddRange(activeCourse, completedCourse, cancelledCourse);
        await context.SaveChangesAsync();

        var activeEnrolment = Enrollment.Create(studentId, activeCourse.Id);
        var activeEnrolledAtUtc = new DateTime(
            2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        context.Enrollments.Add(activeEnrolment);
        context.Entry(activeEnrolment).Property(enrolment => enrolment.EnrolledAtUtc)
            .CurrentValue = activeEnrolledAtUtc;

        var completedEnrolment = Enrollment.Create(studentId, completedCourse.Id);
        completedEnrolment.Complete();
        var completedEnrolledAtUtc = new DateTime(
            2026, 2, 1, 0, 0, 0, DateTimeKind.Utc);
        context.Enrollments.Add(completedEnrolment);
        context.Entry(completedEnrolment)
            .Property(enrolment => enrolment.EnrolledAtUtc)
            .CurrentValue = completedEnrolledAtUtc;

        var cancelledEnrolment = Enrollment.Create(studentId, cancelledCourse.Id);
        cancelledEnrolment.Cancel();
        context.Enrollments.Add(cancelledEnrolment);

        var otherStudentEnrolment = Enrollment.Create(
            "student-2", activeCourse.Id);
        context.Enrollments.Add(otherStudentEnrolment);
        await context.SaveChangesAsync();

        var repository = new EnrollmentRepository(context);

        var result = await repository.GetStudentEnrollmentsAsync(
            studentId, CancellationToken.None);

        Assert.Equal(2, result.Count);
        Assert.Equal(completedCourse.Id, result[0].CourseId);
        Assert.Equal("Completed course", result[0].CourseTitle);
        Assert.Equal(200m, result[0].Price);
        Assert.Equal(EnrollmentStatus.Completed, result[0].EnrollmentStatus);
        Assert.Equal(completedEnrolledAtUtc, result[0].EnrolledAtUtc);
        Assert.NotNull(result[0].CompletedAtUtc);

        Assert.Equal(activeCourse.Id, result[1].CourseId);
        Assert.Equal("Active course", result[1].CourseTitle);
        Assert.Equal(100m, result[1].Price);
        Assert.Equal(EnrollmentStatus.Active, result[1].EnrollmentStatus);
        Assert.Equal(activeEnrolledAtUtc, result[1].EnrolledAtUtc);
        Assert.Null(result[1].CompletedAtUtc);
    }

    [Fact]
    public async Task GetByStudentAndCourseAsync_ReturnsMatchingCancelledEnrollmentOnly()
    {
        await using var connection = new SqliteConnection(
            "Data Source=:memory:;Foreign Keys=False");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var course = CreateCourse("Test course", 100m);
        context.Courses.Add(course);
        await context.SaveChangesAsync();

        var cancelledEnrollment = Enrollment.Create("student-1", course.Id);
        cancelledEnrollment.Cancel();
        context.Enrollments.Add(cancelledEnrollment);
        await context.SaveChangesAsync();

        var repository = new EnrollmentRepository(context);

        var matching = await repository.GetByStudentAndCourseAsync(
            "student-1", course.Id, CancellationToken.None);
        var wrongStudent = await repository.GetByStudentAndCourseAsync(
            "student-2", course.Id, CancellationToken.None);
        var wrongCourse = await repository.GetByStudentAndCourseAsync(
            "student-1", Guid.NewGuid(), CancellationToken.None);

        Assert.NotNull(matching);
        Assert.Equal(cancelledEnrollment.Id, matching.Id);
        Assert.Equal(EnrollmentStatus.Cancelled, matching.Status);
        Assert.Null(wrongStudent);
        Assert.Null(wrongCourse);
    }

    private static Course CreateCourse(string title, decimal price)
    {
        return Course.Create(
            title,
            "Course description",
            price,
            "instructor-1",
            Guid.NewGuid());
    }
}
