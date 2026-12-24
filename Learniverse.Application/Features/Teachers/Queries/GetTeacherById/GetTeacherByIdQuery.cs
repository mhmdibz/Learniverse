using Learniverse.Application.Common.DTOs;
using MediatR;

namespace Learniverse.Application.Features.Teachers.Queries.GetTeacherById;

public sealed record GetTeacherByIdQuery(Guid TeacherProfileId)
    : IRequest<TeacherProfileDto>;
