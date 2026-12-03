using Learniverse.Application.Exceptions;
using Learniverse.Application.Features.Lessons.Queries.GetLessonById;
using Learniverse.Application.Interfaces.Common;
using Learniverse.Application.Interfaces.Repositories;
using Learniverse.Domain.Entities;
using Learniverse.Domain.Enums;
using Moq;

namespace Learniverse.UnitTests;

public sealed class PublicLessonPreviewQueryHandlerTests
{
    private readonly Mock<ILessonRepository> _lessonRepository = new();
    private readonly Mock<ISectionRepository> _sectionRepository = new();
    private readonly Mock<ICourseRepository> _courseRepository = new();
    private readonly Mock<ICourseVisibilityPolicy> _visibilityPolicy = new();

    [Theory]
    [InlineData(CourseStatus.Published, true, true)]
    [InlineData(CourseStatus.Published, false, false)]
    [InlineData(CourseStatus.Draft, true, false)]
    [InlineData(CourseStatus.Archived, true, false)]
    public async Task Handle_PublicUserCanReadOnlyPublishedPreviewLessons(
        CourseStatus courseStatus,
        bool isPreview,
        bool expectedAllowed)
    {
        var (course, section, lesson) = CreateLesson(courseStatus, isPreview);
        SetupContent(course, section, lesson, isAdminOrOwner: false);

        var handler = CreateHandler();

        if (expectedAllowed)
        {
            var response = await handler.Handle(
                new GetLessonByIdQuery(lesson.Id), CancellationToken.None);

            Assert.Equal(lesson.Id, response.Id);
            Assert.True(response.IsPreview);
        }
        else
        {
            await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
                new GetLessonByIdQuery(lesson.Id), CancellationToken.None));
        }
    }

    [Theory]
    [InlineData(CourseStatus.Draft)]
    [InlineData(CourseStatus.Archived)]
    public async Task Handle_AdminOrOwnerCanReadNonPreviewLessons(
        CourseStatus courseStatus)
    {
        var (course, section, lesson) = CreateLesson(
            courseStatus, isPreview: false);
        SetupContent(course, section, lesson, isAdminOrOwner: true);

        var response = await CreateHandler().Handle(
            new GetLessonByIdQuery(lesson.Id), CancellationToken.None);

        Assert.Equal(lesson.Id, response.Id);
        Assert.False(response.IsPreview);
    }

    private GetLessonByIdQueryHandler CreateHandler()
    {
        return new GetLessonByIdQueryHandler(
            _lessonRepository.Object,
            _sectionRepository.Object,
            _courseRepository.Object,
            _visibilityPolicy.Object);
    }

    private void SetupContent(
        Course course,
        Section section,
        Lesson lesson,
        bool isAdminOrOwner)
    {
        _lessonRepository.Setup(repository =>
                repository.GetByIdIncludingUnpublishedAsync(
                    lesson.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(lesson);
        _sectionRepository.Setup(repository =>
                repository.GetByIdIncludingUnpublishedAsync(
                    section.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(section);
        _courseRepository.Setup(repository => repository.GetByIdAsync(
                course.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(course);
        _visibilityPolicy.Setup(policy => policy.IsAdminOrOwner(
                course.InstructorId))
            .Returns(isAdminOrOwner);
    }

    private static (Course Course, Section Section, Lesson Lesson) CreateLesson(
        CourseStatus courseStatus,
        bool isPreview)
    {
        var course = Course.Create(
            "Test course", "Course description", 100m,
            "instructor-1", Guid.NewGuid());
        var section = course.AddSection("Section 1", "Description", 1);
        var lesson = section.AddLesson(
            "Lesson 1", "Lesson description", 1,
            ContentType.Video, isPreview);

        if (courseStatus == CourseStatus.Published)
            course.ChangeStatus(CourseStatus.Published);
        else if (courseStatus == CourseStatus.Archived)
            course.ChangeStatus(CourseStatus.Archived);

        return (course, section, lesson);
    }
}
