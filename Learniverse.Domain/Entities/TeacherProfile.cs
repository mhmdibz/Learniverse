using Learniverse.Domain.Common;
using Learniverse.Domain.Exceptions;

namespace Learniverse.Domain.Entities;

public class TeacherProfile : AuditableEntity
{
    private TeacherProfile() { }

    private TeacherProfile(
        string userId,
        string specialization,
        string? bio,
        int? experienceYears)
    {
        Id = Guid.CreateVersion7();
        UserId = userId;
        Specialization = specialization;
        Bio = bio;
        ExperienceYears = experienceYears;
    }

    public string UserId { get; private set; } = default!;
    public string Specialization { get; private set; } = default!;
    public string? Bio { get; private set; }
    public int? ExperienceYears { get; private set; }

    public static TeacherProfile Create(
        string userId,
        string specialization,
        string? bio = null,
        int? experienceYears = null)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new DomainException("User ID is required.");

        if (string.IsNullOrWhiteSpace(specialization))
            throw new DomainException("Specialization is required.");

        if (experienceYears is < 0)
            throw new DomainException("Experience years cannot be negative.");

        return new TeacherProfile(userId, specialization, bio, experienceYears);
    }

    public void UpdateProfile(string specialization, string? bio, int? experienceYears)
    {
        if (string.IsNullOrWhiteSpace(specialization))
            throw new DomainException("Specialization is required.");

        if (experienceYears is < 0)
            throw new DomainException("Experience years cannot be negative.");

        Specialization = specialization;
        Bio = bio;
        ExperienceYears = experienceYears;
    }

}
