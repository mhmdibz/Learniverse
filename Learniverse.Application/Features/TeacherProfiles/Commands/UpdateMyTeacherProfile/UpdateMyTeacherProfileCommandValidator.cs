using FluentValidation;

namespace Learniverse.Application.Features.TeacherProfiles.Commands.UpdateMyTeacherProfile;

public sealed class UpdateMyTeacherProfileCommandValidator
    : AbstractValidator<UpdateMyTeacherProfileCommand>
{
    public UpdateMyTeacherProfileCommandValidator()
    {
        RuleFor(command => command.Specialization)
            .NotEmpty()
            .MaximumLength(150);

        RuleFor(command => command.Bio)
            .MaximumLength(4000);

        RuleFor(command => command.ExperienceYears)
            .GreaterThanOrEqualTo(0)
            .When(command => command.ExperienceYears.HasValue);
    }
}
