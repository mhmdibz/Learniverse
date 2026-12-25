using Learniverse.Domain.Entities;

namespace Learniverse.Application.Interfaces.Repositories;

public interface IStudentProfileRepository
{
    Task<StudentProfile?> GetByUserIdAsync(
        string userId,
        CancellationToken cancellationToken);

    Task AddAsync(
        StudentProfile profile,
        CancellationToken cancellationToken);
}
