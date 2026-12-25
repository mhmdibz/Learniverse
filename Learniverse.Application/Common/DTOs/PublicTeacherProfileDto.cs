namespace Learniverse.Application.Common.DTOs;

public sealed record PublicTeacherProfileDto(
    Guid Id,
    string Specialization,
    string? Bio,
    int? ExperienceYears,
    DateTime CreatedAtUtc);
