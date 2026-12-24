using FluentValidation;

namespace Learniverse.Application.Features.StudentProfiles.Commands.UpdateMyStudentProfile;

public sealed class UpdateMyStudentProfileCommandValidator
    : AbstractValidator<UpdateMyStudentProfileCommand>
{
    public UpdateMyStudentProfileCommandValidator()
    {
        RuleFor(command => command.Bio)
            .MaximumLength(1000);

        RuleFor(command => command.AvatarUrl)
            .MaximumLength(2048);
    }
}
