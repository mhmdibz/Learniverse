using MediatR;

namespace Learniverse.Application.Features.Teachers.Commands.CreateTeacher;

public sealed record CreateTeacherCommand(
    string FullName,
    string UserName,
    string Email,
    string Password,
    string Specialization,
    string? Bio,
    int? ExperienceYears) : IRequest<CreateTeacherResponse>;
