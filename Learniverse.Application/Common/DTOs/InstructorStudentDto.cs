using Learniverse.Domain.Enum;

namespace Learniverse.Application.Common.DTOs;

public sealed record InstructorStudentDto(
    string UserId,
    string FullName,
    string Email,
    string? AvatarUrl,
    EnrollmentStatus EnrollmentStatus,
    DateTime EnrolledAtUtc,
    DateTime? CompletedAtUtc);
