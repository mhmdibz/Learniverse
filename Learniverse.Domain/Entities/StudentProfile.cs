using Learniverse.Domain.Common;
using Learniverse.Domain.Exceptions;

namespace Learniverse.Domain.Entities;

public class StudentProfile : AuditableEntity
{
    private StudentProfile() { }

    private StudentProfile(string userId, string? bio, string? avatarUrl)
    {
        Id = Guid.CreateVersion7();
        UserId = userId;
        Bio = bio;
        AvatarUrl = avatarUrl;
    }

    public string UserId { get; private set; } = default!;
    public string? Bio { get; private set; }
    public string? AvatarUrl { get; private set; }

    public static StudentProfile Create(string userId, string? bio = null, string? avatarUrl = null)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new DomainException("User ID is required.");

        return new StudentProfile(userId, bio, avatarUrl);
    }

    public void Update(string? bio, string? avatarUrl)
    {
        Bio = bio;
        AvatarUrl = avatarUrl;
    }
}
