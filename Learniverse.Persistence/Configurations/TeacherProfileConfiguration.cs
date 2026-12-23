using Learniverse.Domain.Entities;
using Learniverse.Persistence.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Learniverse.Persistence.Configurations;

public class TeacherProfileConfiguration
    : IEntityTypeConfiguration<TeacherProfile>
{
    public void Configure(EntityTypeBuilder<TeacherProfile> builder)
    {
        builder.ToTable("TeacherProfiles");

        builder.HasKey(profile => profile.Id);

        builder.Property(profile => profile.UserId)
            .IsRequired()
            .HasMaxLength(450);

        builder.Property(profile => profile.Specialization)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(profile => profile.Bio)
            .HasMaxLength(4000);

        builder.HasIndex(profile => profile.UserId)
            .IsUnique();

        builder.HasOne<ApplicationUser>()
            .WithOne()
            .HasForeignKey<TeacherProfile>(profile => profile.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
