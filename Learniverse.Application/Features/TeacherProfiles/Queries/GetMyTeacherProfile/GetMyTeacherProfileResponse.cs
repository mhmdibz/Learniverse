namespace Learniverse.Application.Features.TeacherProfiles.Queries.GetMyTeacherProfile;

public sealed record GetMyTeacherProfileResponse(
    Guid Id,
    string UserId,
    string Specialization,
    string? Bio,
    int? ExperienceYears,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);
