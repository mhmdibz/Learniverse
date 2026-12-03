using Learniverse.Application.Exceptions;
using Learniverse.Application.Interfaces.Common;
using Learniverse.Application.Interfaces.Repositories;
using Learniverse.Application.Services;
using Learniverse.Domain.Entities;
using Learniverse.Domain.Enums;
using Moq;

namespace Learniverse.UnitTests;

public sealed class CourseContentAccessServiceTests
{
    private readonly Mock<ICourseRepository> _courseRepository = new();
    private readonly Mock<IEnrollmentRepository> _enrollmentRepository = new();
    private readonly Mock<ICourseVisibilityPolicy> _visibilityPolicy = new();
    private readonly Mock<ICurrentUserService> _currentUserService = new();

    [Fact]
    public async Task CanViewCourseAsync_PublishedCourse_IsPublic()
    {
        var course = CreateCourse(CourseStatus.Published);
        _visibilityPolicy.Setup(policy => policy.IsAdminOrOwner(course.InstructorId))
            .Returns(false);

        var result = await CreateService().CanViewCourseAsync(
            course, CancellationToken.None);

        Assert.True(result);
        _enrollmentRepository.Verify(
            repository => repository.HasAccessAsync(
                It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task CanViewCourseAsync_DraftCourseForNonOwner_ReturnsFalse()
    {
        var course = CreateCourse(CourseStatus.Draft);
        _visibilityPolicy.Setup(policy => policy.IsAdminOrOwner(course.InstructorId))
            .Returns(false);

        var result = await CreateService().CanViewCourseAsync(
            course, CancellationToken.None);

        Assert.False(result);
        _enrollmentRepository.Verify(
            repository => repository.HasAccessAsync(
                It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CanViewCourseAsync_ArchivedCourse_UsesEnrollmentAccess(
        bool hasAccess)
    {
        var course = CreateCourse(CourseStatus.Archived);
        _visibilityPolicy.Setup(policy => policy.IsAdminOrOwner(course.InstructorId))
            .Returns(false);
        _currentUserService.Setup(user => user.UserIdOrNull)
            .Returns("student-1");
        _enrollmentRepository.Setup(repository => repository.HasAccessAsync(
                "student-1", course.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(hasAccess);

        var result = await CreateService().CanViewCourseAsync(
            course, CancellationToken.None);

        Assert.Equal(hasAccess, result);
        _enrollmentRepository.Verify(repository => repository.HasAccessAsync(
            "student-1", course.Id, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CanViewCourseAsync_ArchivedCourseWithoutUser_ReturnsFalse()
    {
        var course = CreateCourse(CourseStatus.Archived);
        _visibilityPolicy.Setup(policy => policy.IsAdminOrOwner(course.InstructorId))
            .Returns(false);
        _currentUserService.Setup(user => user.UserIdOrNull).Returns((string?)null);

        var result = await CreateService().CanViewCourseAsync(
            course, CancellationToken.None);

        Assert.False(result);
        _enrollmentRepository.Verify(
            repository => repository.HasAccessAsync(
                It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task CanViewCourseAsync_AdminOrOwner_CanViewDraftCourse()
    {
        var course = CreateCourse(CourseStatus.Draft);
        _visibilityPolicy.Setup(policy => policy.IsAdminOrOwner(course.InstructorId))
            .Returns(true);

        var result = await CreateService().CanViewCourseAsync(
            course, CancellationToken.None);

        Assert.True(result);
        _enrollmentRepository.Verify(
            repository => repository.HasAccessAsync(
                It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task EnsureCanReadAllLessonsAsync_MissingCourse_ThrowsNotFound()
    {
        var courseId = Guid.NewGuid();
        _courseRepository.Setup(repository => repository.GetByIdAsync(
                courseId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Course?)null);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            CreateService().EnsureCanReadAllLessonsAsync(
                courseId, CancellationToken.None));
    }

    [Fact]
    public async Task EnsureCanReadAllLessonsAsync_DraftCourseForStudent_ThrowsNotFound()
    {
        var course = CreateCourse(CourseStatus.Draft);
        SetupCourse(course);
        _visibilityPolicy.Setup(policy => policy.IsAdminOrOwner(course.InstructorId))
            .Returns(false);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            CreateService().EnsureCanReadAllLessonsAsync(
                course.Id, CancellationToken.None));

        _enrollmentRepository.Verify(
            repository => repository.HasAccessAsync(
                It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task EnsureCanReadAllLessonsAsync_ArchivedCourseWithoutEnrollment_ThrowsNotFound()
    {
        var course = CreateCourse(CourseStatus.Archived);
        SetupCourse(course);
        SetupStudentWithoutAccess(course);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            CreateService().EnsureCanReadAllLessonsAsync(
                course.Id, CancellationToken.None));
    }

    [Fact]
    public async Task EnsureCanReadAllLessonsAsync_PublishedCourseWithoutEnrollment_ThrowsForbidden()
    {
        var course = CreateCourse(CourseStatus.Published);
        SetupCourse(course);
        SetupStudentWithoutAccess(course);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            CreateService().EnsureCanReadAllLessonsAsync(
                course.Id, CancellationToken.None));
    }

    [Theory]
    [InlineData(CourseStatus.Published)]
    [InlineData(CourseStatus.Archived)]
    public async Task EnsureCanReadAllLessonsAsync_EnrolledStudent_CanReadLessons(
        CourseStatus status)
    {
        var course = CreateCourse(status);
        SetupCourse(course);
        SetupStudentWithAccess(course);

        await CreateService().EnsureCanReadAllLessonsAsync(
            course.Id, CancellationToken.None);
    }

    [Fact]
    public async Task EnsureCanReadAllLessonsAsync_AdminOrOwner_CanReadDraftLessons()
    {
        var course = CreateCourse(CourseStatus.Draft);
        SetupCourse(course);
        _visibilityPolicy.Setup(policy => policy.IsAdminOrOwner(course.InstructorId))
            .Returns(true);

        await CreateService().EnsureCanReadAllLessonsAsync(
            course.Id, CancellationToken.None);

        _enrollmentRepository.Verify(
            repository => repository.HasAccessAsync(
                It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    private CourseContentAccessService CreateService()
    {
        return new CourseContentAccessService(
            _courseRepository.Object,
            _enrollmentRepository.Object,
            _visibilityPolicy.Object,
            _currentUserService.Object);
    }

    private void SetupCourse(Course course)
    {
        _courseRepository.Setup(repository => repository.GetByIdAsync(
                course.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(course);
    }

    private void SetupStudentWithoutAccess(Course course)
    {
        _visibilityPolicy.Setup(policy => policy.IsAdminOrOwner(course.InstructorId))
            .Returns(false);
        _currentUserService.Setup(user => user.UserIdOrNull)
            .Returns("student-1");
        _enrollmentRepository.Setup(repository => repository.HasAccessAsync(
                "student-1", course.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
    }

    private void SetupStudentWithAccess(Course course)
    {
        _visibilityPolicy.Setup(policy => policy.IsAdminOrOwner(course.InstructorId))
            .Returns(false);
        _currentUserService.Setup(user => user.UserIdOrNull)
            .Returns("student-1");
        _enrollmentRepository.Setup(repository => repository.HasAccessAsync(
                "student-1", course.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
    }

    private static Course CreateCourse(CourseStatus status)
    {
        var course = Course.Create(
            "Test course", "Course description", 100m,
            "instructor-1", Guid.NewGuid());

        if (status == CourseStatus.Published)
        {
            course.AddSection("Section 1", "Description", 1);
            course.ChangeStatus(CourseStatus.Published);
        }
        else if (status == CourseStatus.Archived)
        {
            course.ChangeStatus(CourseStatus.Archived);
        }

        return course;
    }
}
