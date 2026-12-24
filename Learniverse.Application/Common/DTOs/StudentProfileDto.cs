namespace Learniverse.Application.Common.DTOs;

public sealed record StudentProfileDto(
    Guid Id,
    string UserId,
    string? Bio,
    string? AvatarUrl,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);
