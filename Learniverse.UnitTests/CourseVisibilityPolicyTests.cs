using Learniverse.Application.Common.Constants;
using Learniverse.Application.Interfaces.Common;
using Learniverse.Application.Services;
using Moq;

namespace Learniverse.UnitTests;

public sealed class CourseVisibilityPolicyTests
{
    [Fact]
    public void IsAdminOrOwner_AdminCanViewAnyCourse()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(user => user.Roles)
            .Returns(new[] { Roles.Admin });
        currentUser.Setup(user => user.UserIdOrNull)
            .Returns("admin-1");

        var policy = new CourseVisibilityPolicy(currentUser.Object);

        Assert.True(policy.IsAdminOrOwner("instructor-1"));
    }

    [Fact]
    public void IsAdminOrOwner_CourseOwnerCanViewWithoutAdminRole()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(user => user.Roles)
            .Returns(new[] { Roles.Instructor });
        currentUser.Setup(user => user.UserIdOrNull)
            .Returns("instructor-1");

        var policy = new CourseVisibilityPolicy(currentUser.Object);

        Assert.True(policy.IsAdminOrOwner("instructor-1"));
    }

    [Fact]
    public void IsAdminOrOwner_NonOwnerNonAdminCannotViewCourse()
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(user => user.Roles)
            .Returns(new[] { Roles.Student });
        currentUser.Setup(user => user.UserIdOrNull)
            .Returns("student-1");

        var policy = new CourseVisibilityPolicy(currentUser.Object);

        Assert.False(policy.IsAdminOrOwner("instructor-1"));
    }
}
