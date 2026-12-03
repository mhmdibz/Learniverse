using Learniverse.Application.Exceptions;
using Learniverse.Application.Features.Sections.Queries.GetSectionById;
using Learniverse.Application.Interfaces.Common;
using Learniverse.Application.Interfaces.Repositories;
using Learniverse.Domain.Entities;
using Learniverse.Domain.Enums;
using Moq;

namespace Learniverse.UnitTests;

public sealed class GetSectionByIdQueryHandlerTests
{
    private readonly Mock<ISectionRepository> _sectionRepository = new();
    private readonly Mock<ICourseRepository> _courseRepository = new();
    private readonly Mock<ICourseContentAccessService> _accessService = new();

    [Theory]
    [InlineData(CourseStatus.Draft)]
    [InlineData(CourseStatus.Archived)]
    public async Task Handle_WhenCourseIsNotVisible_ThrowsNotFound(
        CourseStatus status)
    {
        var (course, section) = CreateCourseWithSection(status);
        SetupSectionAndCourse(course, section);
        _accessService.Setup(access => access.CanViewCourseAsync(
                course, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        await Assert.ThrowsAsync<NotFoundException>(() => CreateHandler().Handle(
            new GetSectionByIdQuery(section.Id), CancellationToken.None));
    }

    [Fact]
    public async Task Handle_WhenArchivedCourseIsVisible_ReturnsSection()
    {
        var (course, section) = CreateCourseWithSection(CourseStatus.Archived);
        SetupSectionAndCourse(course, section);
        _accessService.Setup(access => access.CanViewCourseAsync(
                course, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await CreateHandler().Handle(
            new GetSectionByIdQuery(section.Id), CancellationToken.None);

        Assert.Equal(section.Id, result.Id);
        Assert.Equal(section.Title, result.Title);
        Assert.Equal(course.Id, result.CourseId);
    }

    private GetSectionByIdQueryHandler CreateHandler()
    {
        return new GetSectionByIdQueryHandler(
            _sectionRepository.Object,
            _courseRepository.Object,
            _accessService.Object);
    }

    private void SetupSectionAndCourse(Course course, Section section)
    {
        _sectionRepository.Setup(repository =>
                repository.GetByIdIncludingUnpublishedAsync(
                    section.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(section);
        _courseRepository.Setup(repository => repository.GetByIdAsync(
                course.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(course);
    }

    private static (Course Course, Section Section) CreateCourseWithSection(
        CourseStatus status)
    {
        var course = Course.Create(
            "Test course", "Course description", 100m,
            "instructor-1", Guid.NewGuid());
        var section = course.AddSection("Section 1", "Description", 1);

        if (status == CourseStatus.Archived)
            course.ChangeStatus(CourseStatus.Archived);
        else if (status == CourseStatus.Published)
            course.ChangeStatus(CourseStatus.Published);

        return (course, section);
    }
}
