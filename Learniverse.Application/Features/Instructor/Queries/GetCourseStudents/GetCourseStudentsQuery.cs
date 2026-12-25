using Learniverse.Application.Common.DTOs;
using Learniverse.Application.Common.Models;
using MediatR;

namespace Learniverse.Application.Features.Instructor.Queries.GetCourseStudents;

public sealed record GetCourseStudentsQuery(Guid CourseId, int PageNumber = 1, int PageSize = 20)
    : IRequest<PagedResult<InstructorStudentDto>>;
