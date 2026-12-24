using FluentValidation;

namespace Learniverse.Application.Features.Teachers.Commands.UpdateTeacher;

public sealed class UpdateTeacherCommandValidator
    : AbstractValidator<UpdateTeacherCommand>
{
    public UpdateTeacherCommandValidator()
    {
        RuleFor(command => command.TeacherProfileId).NotEmpty();
        RuleFor(command => command.Specialization).NotEmpty().MaximumLength(150);
        RuleFor(command => command.Bio).MaximumLength(4000);
        RuleFor(command => command.ExperienceYears)
            .GreaterThanOrEqualTo(0)
            .When(command => command.ExperienceYears.HasValue);
    }
}
