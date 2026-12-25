using System.Collections.Generic;
using Learniverse.Application.Common.DTOs;
using Learniverse.Application.Common.Models;
using Learniverse.Domain.Entities;

namespace Learniverse.Application.Interfaces.Repositories;

public interface IEnrollmentRepository
{
    Task<bool> HasAccessAsync(
        string studentId,
        Guid courseId,
        CancellationToken cancellationToken);
    Task<Enrollment?> GetByStudentAndCourseAsync(
    string studentId,
    Guid courseId,
    CancellationToken cancellationToken);

    Task<IReadOnlyList<StudentEnrollmentDto>> GetStudentEnrollmentsAsync(
        string studentId,
        CancellationToken cancellationToken);

    Task<PagedResult<InstructorStudentDto>?> GetInstructorCourseStudentsAsync(
        string instructorId,
        Guid courseId,
        bool isAdmin,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken);

    Task AddAsync(
        Enrollment enrollment,
        CancellationToken cancellationToken);
}
