using Learniverse.Domain.Entities;
using Learniverse.Persistence.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Learniverse.Persistence.Configurations;

public class StudentProfileConfiguration
    : IEntityTypeConfiguration<StudentProfile>
{
    public void Configure(EntityTypeBuilder<StudentProfile> builder)
    {
        builder.ToTable("StudentProfiles");

        builder.HasKey(profile => profile.Id);

        builder.Property(profile => profile.UserId)
            .IsRequired()
            .HasMaxLength(450);

        builder.Property(profile => profile.Bio)
            .HasMaxLength(1000);

        builder.Property(profile => profile.AvatarUrl)
            .HasMaxLength(2048);

        builder.HasIndex(profile => profile.UserId)
            .IsUnique();

        builder.HasOne<ApplicationUser>()
            .WithOne()
            .HasForeignKey<StudentProfile>(profile => profile.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
