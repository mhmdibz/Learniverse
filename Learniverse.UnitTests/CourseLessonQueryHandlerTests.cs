using Learniverse.Application.Common.DTOs;
using Learniverse.Application.Exceptions;
using Learniverse.Application.Features.Lessons.Queries.GetLessonForCourse;
using Learniverse.Application.Features.Lessons.Queries.GetLessonsForCourse;
using Learniverse.Application.Interfaces.Common;
using Learniverse.Application.Interfaces.Repositories;
using Learniverse.Application.Services;
using Learniverse.Domain.Entities;
using Learniverse.Domain.Enums;
using Moq;

namespace Learniverse.UnitTests;

public sealed class CourseLessonQueryHandlerTests
{
    private readonly Mock<ILessonRepository> _lessonRepository = new();
    private readonly Mock<ICourseContentAccessService> _accessService = new();

    [Fact]
    public async Task GetLessonsForCourse_WhenAccessIsDenied_DoesNotLoadLessons()
    {
        var courseId = Guid.NewGuid();
        _accessService.Setup(access => access.EnsureCanReadAllLessonsAsync(
                courseId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new NotFoundException(nameof(Course), courseId));

        var handler = new GetLessonsForCourseQueryHandler(
            _lessonRepository.Object, _accessService.Object);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new GetLessonsForCourseQuery(courseId), CancellationToken.None));

        _lessonRepository.Verify(repository => repository.GetAllByCourseIdAsync(
            It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetLessonsForCourse_WhenAccessIsGranted_LoadsCourseLessons()
    {
        var courseId = Guid.NewGuid();
        _accessService.Setup(access => access.EnsureCanReadAllLessonsAsync(
                courseId, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _lessonRepository.Setup(repository => repository.GetAllByCourseIdAsync(
                courseId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<LessonListDto>());

        var handler = new GetLessonsForCourseQueryHandler(
            _lessonRepository.Object, _accessService.Object);

        var result = await handler.Handle(
            new GetLessonsForCourseQuery(courseId), CancellationToken.None);

        Assert.Empty(result);
        _lessonRepository.Verify(repository => repository.GetAllByCourseIdAsync(
            courseId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetLessonForCourse_WhenAccessIsDenied_DoesNotLoadLesson()
    {
        var courseId = Guid.NewGuid();
        var lessonId = Guid.NewGuid();
        _accessService.Setup(access => access.EnsureCanReadAllLessonsAsync(
                courseId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new NotFoundException(nameof(Course), courseId));

        var handler = new GetLessonForCourseQueryHandler(
            _accessService.Object, _lessonRepository.Object);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new GetLessonForCourseQuery(courseId, lessonId),
            CancellationToken.None));

        _lessonRepository.Verify(repository => repository.GetByIdForCourseAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GetLessonForCourse_WhenAccessIsGranted_ReturnsRequestedLesson()
    {
        var course = Course.Create(
            "Test course", "Course description", 100m,
            "instructor-1", Guid.NewGuid());
        var section = course.AddSection("Section 1", "Description", 1);
        var lesson = section.AddLesson(
            "Lesson 1", "Lesson description", 1, ContentType.Video);

        _accessService.Setup(access => access.EnsureCanReadAllLessonsAsync(
                course.Id, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _lessonRepository.Setup(repository => repository.GetByIdForCourseAsync(
                course.Id, lesson.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(lesson);

        var handler = new GetLessonForCourseQueryHandler(
            _accessService.Object, _lessonRepository.Object);

        var result = await handler.Handle(
            new GetLessonForCourseQuery(course.Id, lesson.Id),
            CancellationToken.None);

        Assert.Equal(lesson.Id, result.Id);
        Assert.Equal(lesson.Title, result.Title);
        Assert.Equal(lesson.SectionId, result.SectionId);
    }
}
