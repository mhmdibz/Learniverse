namespace Learniverse.Application.Features.Teachers.Commands.CreateTeacher;

public sealed record CreateTeacherResponse(
    string UserId,
    Guid TeacherProfileId,
    string FullName,
    string UserName,
    string Email,
    string Specialization,
    string? Bio,
    int? ExperienceYears);
