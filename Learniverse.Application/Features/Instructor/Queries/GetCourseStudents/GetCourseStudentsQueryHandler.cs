using Learniverse.Application.Common.DTOs;
using Learniverse.Application.Common.Models;
using Learniverse.Application.Interfaces.Common;
using Learniverse.Application.Interfaces.Repositories;
using Learniverse.Application.Exceptions;
using MediatR;

namespace Learniverse.Application.Features.Instructor.Queries.GetCourseStudents;

public sealed class GetCourseStudentsQueryHandler
    : IRequestHandler<GetCourseStudentsQuery, PagedResult<InstructorStudentDto>>
{
    private readonly IEnrollmentRepository _enrollmentRepository;
    private readonly ICurrentUserService _currentUser;

    public GetCourseStudentsQueryHandler(
        IEnrollmentRepository enrollmentRepository,
        ICurrentUserService currentUser)
    {
        _enrollmentRepository = enrollmentRepository;
        _currentUser = currentUser;
    }

    public async Task<PagedResult<InstructorStudentDto>> Handle(
        GetCourseStudentsQuery request,
        CancellationToken cancellationToken)
    {
        var students = await _enrollmentRepository.GetInstructorCourseStudentsAsync(
            _currentUser.UserId,
            request.CourseId,
            _currentUser.Roles.Contains("Admin", StringComparer.OrdinalIgnoreCase),
            request.PageNumber,
            request.PageSize,
            cancellationToken);

        if (students is null)
            throw new ForbiddenException("The course does not belong to the current instructor.");

        return students;
    }
}
