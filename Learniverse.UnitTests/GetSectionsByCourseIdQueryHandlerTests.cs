using Learniverse.Application.Exceptions;
using Learniverse.Application.Common.DTOs;
using Learniverse.Application.Features.Sections.Queries.GetSectionsByCourseId;
using Learniverse.Application.Interfaces.Common;
using Learniverse.Application.Interfaces.Repositories;
using Learniverse.Application.Services;
using Learniverse.Domain.Entities;
using Learniverse.Domain.Enums;
using Moq;

namespace Learniverse.UnitTests;

public sealed class GetSectionsByCourseIdQueryHandlerTests
{
    private readonly Mock<ICourseRepository> _courseRepository = new();
    private readonly Mock<ISectionRepository> _sectionRepository = new();
    private readonly Mock<ICourseContentAccessService> _accessService = new();

    [Theory]
    [InlineData(CourseStatus.Draft)]
    [InlineData(CourseStatus.Archived)]
    public async Task Handle_WhenCourseIsNotVisible_ThrowsNotFoundWithoutLoadingSections(
        CourseStatus status)
    {
        var course = CreateCourse(status);
        _courseRepository.Setup(repository => repository.GetByIdAsync(
                course.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(course);
        _accessService.Setup(access => access.CanViewCourseAsync(
                course, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var handler = CreateHandler();

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new GetSectionsByCourseIdQuery(course.Id),
            CancellationToken.None));

        _sectionRepository.Verify(repository =>
            repository.GetByCourseIdIncludingUnpublishedAsync(
                It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_WhenArchivedCourseIsVisible_LoadsItsSections()
    {
        var course = CreateCourse(CourseStatus.Archived);
        _courseRepository.Setup(repository => repository.GetByIdAsync(
                course.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(course);
        _accessService.Setup(access => access.CanViewCourseAsync(
                course, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _sectionRepository.Setup(repository =>
                repository.GetByCourseIdIncludingUnpublishedAsync(
                    course.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<SectionListDto>());

        var result = await CreateHandler().Handle(
            new GetSectionsByCourseIdQuery(course.Id),
            CancellationToken.None);

        Assert.Empty(result);
        _sectionRepository.Verify(repository =>
            repository.GetByCourseIdIncludingUnpublishedAsync(
                course.Id, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_WhenCourseDoesNotExist_ThrowsNotFoundWithoutCheckingAccess()
    {
        var courseId = Guid.NewGuid();
        _courseRepository.Setup(repository => repository.GetByIdAsync(
                courseId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Course?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => CreateHandler().Handle(
            new GetSectionsByCourseIdQuery(courseId),
            CancellationToken.None));

        _accessService.Verify(access => access.CanViewCourseAsync(
            It.IsAny<Course>(), It.IsAny<CancellationToken>()), Times.Never);
        _sectionRepository.Verify(repository =>
            repository.GetByCourseIdIncludingUnpublishedAsync(
                It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    private GetSectionsByCourseIdQueryHandler CreateHandler()
    {
        return new GetSectionsByCourseIdQueryHandler(
            _courseRepository.Object,
            _sectionRepository.Object,
            _accessService.Object);
    }

    private static Course CreateCourse(CourseStatus status)
    {
        var course = Course.Create(
            "Test course", "Course description", 100m,
            "instructor-1", Guid.NewGuid());

        if (status == CourseStatus.Archived)
            course.ChangeStatus(CourseStatus.Archived);

        return course;
    }
}
