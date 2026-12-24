namespace Learniverse.Application.Features.StudentProfiles.Queries.GetMyStudentProfile;

public sealed record GetMyStudentProfileResponse(
    Guid Id,
    string UserId,
    string? Bio,
    string? AvatarUrl,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);
