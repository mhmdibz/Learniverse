using Learniverse.Domain.Entities;
using Learniverse.Application.Common.DTOs;
using Learniverse.Application.Common.Models;

namespace Learniverse.Application.Interfaces.Repositories;

public interface ITeacherProfileRepository
{
    Task<PagedResult<TeacherProfileDto>> GetAllAsync(int pageNumber, int pageSize, CancellationToken cancellationToken);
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
