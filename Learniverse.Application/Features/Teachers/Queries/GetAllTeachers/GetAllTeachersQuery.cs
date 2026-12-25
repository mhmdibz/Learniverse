using Learniverse.Application.Common.DTOs;
using Learniverse.Application.Common.Models;
using MediatR;
namespace Learniverse.Application.Features.Teachers.Queries.GetAllTeachers;
public sealed record GetAllTeachersQuery(int PageNumber = 1, int PageSize = 20) : IRequest<PagedResult<TeacherProfileDto>>;
