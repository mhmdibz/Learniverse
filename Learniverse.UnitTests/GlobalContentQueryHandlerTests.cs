using Learniverse.Application.Common.Constants;
using Learniverse.Application.Common.DTOs;
using Learniverse.Application.Features.Lessons.Queries.GetAllLessons;
using Learniverse.Application.Features.Sections.Queries.GetAllSections;
using Learniverse.Application.Interfaces.Common;
using Learniverse.Application.Interfaces.Repositories;
using Learniverse.Domain.Enums;
using Moq;

namespace Learniverse.UnitTests;

public sealed class GlobalContentQueryHandlerTests
{
    [Fact]
    public async Task GetAllSections_StudentPassesNonAdminAndUserIdToRepository()
    {
        var studentId = "student-1";
        var section = new SectionListDto(
            Guid.NewGuid(), "Section", "Description", 1, Guid.NewGuid());
        var repository = new Mock<ISectionRepository>();
        repository.Setup(repo => repo.GetAllAsync(
                false, studentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { section });
        var currentUser = CreateCurrentUser(studentId);

        var handler = new GetAllSectionsQueryHandler(
            repository.Object, currentUser.Object);

        var result = await handler.Handle(
            new GetAllSectionsQuery(), CancellationToken.None);

        Assert.Equal(section.Id, Assert.Single(result).Id);
        repository.Verify(repo => repo.GetAllAsync(
            false, studentId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetAllSections_AdminPassesAdminFlagToRepository()
    {
        var adminId = "admin-1";
        var repository = new Mock<ISectionRepository>();
        repository.Setup(repo => repo.GetAllAsync(
                true, adminId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<SectionListDto>());
        var currentUser = CreateCurrentUser(adminId, Roles.Admin);

        var handler = new GetAllSectionsQueryHandler(
            repository.Object, currentUser.Object);

        await handler.Handle(new GetAllSectionsQuery(), CancellationToken.None);

        repository.Verify(repo => repo.GetAllAsync(
            true, adminId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetAllLessons_StudentPassesNonAdminAndUserIdToRepository()
    {
        var studentId = "student-1";
        var lesson = new LessonListDto(
            Guid.NewGuid(), "Preview", "Description", 1,
            ContentType.Video, Guid.NewGuid(), true);
        var repository = new Mock<ILessonRepository>();
        repository.Setup(repo => repo.GetAllAsync(
                false, studentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { lesson });
        var currentUser = CreateCurrentUser(studentId);

        var handler = new GetAllLessonsQueryHandler(
            repository.Object, currentUser.Object);

        var result = await handler.Handle(
            new GetAllLessonsQuery(), CancellationToken.None);

        Assert.Equal(lesson.Id, Assert.Single(result).Id);
        Assert.True(result[0].IsPreview);
        repository.Verify(repo => repo.GetAllAsync(
            false, studentId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetAllLessons_AdminPassesAdminFlagToRepository()
    {
        var adminId = "admin-1";
        var repository = new Mock<ILessonRepository>();
        repository.Setup(repo => repo.GetAllAsync(
                true, adminId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<LessonListDto>());
        var currentUser = CreateCurrentUser(adminId, Roles.Admin);

        var handler = new GetAllLessonsQueryHandler(
            repository.Object, currentUser.Object);

        await handler.Handle(new GetAllLessonsQuery(), CancellationToken.None);

        repository.Verify(repo => repo.GetAllAsync(
            true, adminId, It.IsAny<CancellationToken>()), Times.Once);
    }

    private static Mock<ICurrentUserService> CreateCurrentUser(
        string userId,
        params string[] roles)
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(user => user.UserIdOrNull).Returns(userId);
        currentUser.Setup(user => user.Roles).Returns(roles);
        return currentUser;
    }
}
