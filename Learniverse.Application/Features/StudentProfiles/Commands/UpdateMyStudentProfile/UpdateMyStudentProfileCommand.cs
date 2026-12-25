using Learniverse.Application.Common.DTOs;
using MediatR;

namespace Learniverse.Application.Features.StudentProfiles.Commands.UpdateMyStudentProfile;

public sealed record UpdateMyStudentProfileCommand(
    string? Bio,
    string? AvatarUrl) : IRequest<StudentProfileDto>;
