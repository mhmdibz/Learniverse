using Learniverse.Application.Features.StudentProfiles.Commands.UpdateMyStudentProfile;
using Learniverse.Application.Features.TeacherProfiles.Commands.UpdateMyTeacherProfile;
using Learniverse.Application.Features.Teachers.Commands.CreateTeacher;

namespace Learniverse.UnitTests;

public sealed class ProfileCommandValidatorTests
{
    [Fact]
    public void StudentProfile_WhenBioIsTooLong_IsInvalid()
    {
        var result = new UpdateMyStudentProfileCommandValidator().Validate(new UpdateMyStudentProfileCommand(new string('a', 1001), null));
        Assert.False(result.IsValid);
    }

    [Fact]
    public void TeacherProfile_WhenSpecializationIsMissing_IsInvalid()
    {
        var result = new UpdateMyTeacherProfileCommandValidator().Validate(new UpdateMyTeacherProfileCommand("", null, null));
        Assert.False(result.IsValid);
    }

    [Fact]
    public void TeacherProfile_WhenExperienceIsNegative_IsInvalid()
    {
        var result = new UpdateMyTeacherProfileCommandValidator().Validate(new UpdateMyTeacherProfileCommand("Programming", null, -1));
        Assert.False(result.IsValid);
    }

    [Fact]
    public void CreateTeacher_WhenRequiredFieldsAreValid_IsValid()
    {
        var command = new CreateTeacherCommand("Teacher Name", "teacher1", "teacher@example.com", "Password1!", "Programming", null, 5);
        var result = new CreateTeacherCommandValidator().Validate(command);
        Assert.True(result.IsValid);
    }
}
