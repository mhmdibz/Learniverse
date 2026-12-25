using Learniverse.Application.Interfaces.Repositories;
using Learniverse.Application.Common.DTOs;
using Learniverse.Application.Common.Models;
using Learniverse.Domain.Entities;
using Learniverse.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Learniverse.Persistence.Repositories;

public sealed class TeacherProfileRepository : ITeacherProfileRepository
{
    private readonly AppDbContext _context;

    public TeacherProfileRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<TeacherProfile?> GetByUserIdAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        return _context.TeacherProfiles
            .FirstOrDefaultAsync(
                profile => profile.UserId == userId,
                cancellationToken);
    }

    public async Task<PagedResult<TeacherProfileDto>> GetAllAsync(int pageNumber, int pageSize, CancellationToken cancellationToken)
    {
        var query = _context.TeacherProfiles
            .AsNoTracking()
            .Select(profile => new TeacherProfileDto(
                profile.Id,
                profile.UserId,
                profile.Specialization,
                profile.Bio,
                profile.ExperienceYears,
                profile.CreatedAtUtc,
                profile.UpdatedAtUtc));

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(profile => profile.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<TeacherProfileDto>(items, pageNumber, pageSize, totalCount);
    }

    public Task<TeacherProfile?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        return _context.TeacherProfiles
            .FirstOrDefaultAsync(profile => profile.Id == id, cancellationToken);
    }

    public async Task AddAsync(
        TeacherProfile profile,
        CancellationToken cancellationToken)
    {
        await _context.TeacherProfiles.AddAsync(profile, cancellationToken);
    }
}
