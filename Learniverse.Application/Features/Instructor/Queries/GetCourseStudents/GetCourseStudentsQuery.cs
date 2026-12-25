using Learniverse.Application.Common.DTOs;
using MediatR;

namespace Learniverse.Application.Features.Instructor.Queries.GetCourseStudents;

public sealed record GetCourseStudentsQuery(Guid CourseId)
    : IRequest<IReadOnlyList<InstructorStudentDto>>;
