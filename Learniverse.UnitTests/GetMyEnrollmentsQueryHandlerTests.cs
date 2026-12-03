using Learniverse.Application.Common.DTOs;
using Learniverse.Application.Features.Enrollments.Queries.GetMyEnrollments;
using Learniverse.Application.Interfaces.Common;
using Learniverse.Application.Interfaces.Repositories;
using Learniverse.Domain.Enum;
using Learniverse.Domain.Enums;
using Moq;

namespace Learniverse.UnitTests;

public sealed class GetMyEnrollmentsQueryHandlerTests
{
    [Fact]
    public async Task Handle_UsesCurrentUserAndMapsEnrollmentDetails()
    {
        var studentId = "student-1";
        var courseId = Guid.NewGuid();
        var enrolledAtUtc = new DateTime(
            2026, 2, 1, 0, 0, 0, DateTimeKind.Utc);
        var completedAtUtc = enrolledAtUtc.AddDays(20);
        var enrollment = new StudentEnrollmentDto(
            courseId,
            "Completed course",
            200m,
            CourseStatus.Archived,
            EnrollmentStatus.Completed,
            enrolledAtUtc,
            completedAtUtc);

        var repository = new Mock<IEnrollmentRepository>();
        repository.Setup(repo => repo.GetStudentEnrollmentsAsync(
                studentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { enrollment });

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(user => user.UserId).Returns(studentId);

        var handler = new GetMyEnrollmentsQueryHandler(
            repository.Object, currentUser.Object);

        var result = await handler.Handle(
            new GetMyEnrollmentsQuery(), CancellationToken.None);

        Assert.Collection(result, response =>
        {
            Assert.Equal(courseId, response.CourseId);
            Assert.Equal("Completed course", response.CourseTitle);
            Assert.Equal(200m, response.Price);
            Assert.Equal(CourseStatus.Archived, response.CourseStatus);
            Assert.Equal(EnrollmentStatus.Completed, response.EnrollmentStatus);
            Assert.Equal(enrolledAtUtc, response.EnrolledAtUtc);
            Assert.Equal(completedAtUtc, response.CompletedAtUtc);
        });

        repository.Verify(repo => repo.GetStudentEnrollmentsAsync(
            studentId, It.IsAny<CancellationToken>()), Times.Once);
    }
}
