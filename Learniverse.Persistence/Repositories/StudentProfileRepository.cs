using Learniverse.Application.Interfaces.Repositories;
using Learniverse.Domain.Entities;
using Learniverse.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Learniverse.Persistence.Repositories;

public sealed class StudentProfileRepository : IStudentProfileRepository
{
    private readonly AppDbContext _context;

    public StudentProfileRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<StudentProfile?> GetByUserIdAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        return _context.StudentProfiles
            .FirstOrDefaultAsync(
                profile => profile.UserId == userId,
                cancellationToken);
    }

    public async Task AddAsync(
        StudentProfile profile,
        CancellationToken cancellationToken)
    {
        await _context.StudentProfiles.AddAsync(profile, cancellationToken);
    }
}
