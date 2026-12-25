using Learniverse.Application.Common.DTOs;
using MediatR;
namespace Learniverse.Application.Features.Teachers.Queries.GetAllTeachers;
public sealed record GetAllTeachersQuery : IRequest<IReadOnlyList<TeacherProfileDto>>;
