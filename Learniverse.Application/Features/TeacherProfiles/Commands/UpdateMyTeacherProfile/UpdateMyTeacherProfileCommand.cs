using Learniverse.Application.Common.DTOs;
using MediatR;

namespace Learniverse.Application.Features.TeacherProfiles.Commands.UpdateMyTeacherProfile;

public sealed record UpdateMyTeacherProfileCommand(
    string Specialization,
    string? Bio,
    int? ExperienceYears) : IRequest<TeacherProfileDto>;
