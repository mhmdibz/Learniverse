using Learniverse.Domain.Entities;
using Learniverse.Domain.Enum;
using Learniverse.Persistence.Context;
using Learniverse.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Learniverse.UnitTests;

public sealed class EnrollmentRepositoryTests
{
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
}
