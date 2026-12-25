using Learniverse.Domain.Entities;
using Learniverse.Application.Common.DTOs;

namespace Learniverse.Application.Interfaces.Repositories;

public interface ITeacherProfileRepository
{
    Task<IReadOnlyList<TeacherProfileDto>> GetAllAsync(CancellationToken cancellationToken);
    Task<TeacherProfile?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken);

    Task<TeacherProfile?> GetByUserIdAsync(
        string userId,
        CancellationToken cancellationToken);

    Task AddAsync(
        TeacherProfile profile,
        CancellationToken cancellationToken);
}
