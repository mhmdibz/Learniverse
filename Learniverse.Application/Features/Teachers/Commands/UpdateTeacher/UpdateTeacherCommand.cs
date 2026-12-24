using Learniverse.Application.Common.DTOs;
using MediatR;

namespace Learniverse.Application.Features.Teachers.Commands.UpdateTeacher;

public sealed record UpdateTeacherCommand(
    Guid TeacherProfileId,
    string Specialization,
    string? Bio,
    int? ExperienceYears) : IRequest<TeacherProfileDto>;
