namespace Learniverse.Application.Common.DTOs;

public sealed record TeacherProfileDto(
    Guid Id,
    string UserId,
    string Specialization,
    string? Bio,
    int? ExperienceYears,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);
