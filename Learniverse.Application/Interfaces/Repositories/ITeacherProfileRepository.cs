using Learniverse.Domain.Entities;

namespace Learniverse.Application.Interfaces.Repositories;

public interface ITeacherProfileRepository
{
    Task<TeacherProfile?> GetByUserIdAsync(
        string userId,
        CancellationToken cancellationToken);

    Task AddAsync(
        TeacherProfile profile,
        CancellationToken cancellationToken);
}
