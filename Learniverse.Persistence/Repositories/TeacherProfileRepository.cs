using Learniverse.Application.Interfaces.Repositories;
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
