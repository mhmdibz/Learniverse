using FluentValidation;

namespace Learniverse.Application.Features.Teachers.Commands.CreateTeacher;

public sealed class CreateTeacherCommandValidator
    : AbstractValidator<CreateTeacherCommand>
{
    public CreateTeacherCommandValidator()
    {
        RuleFor(command => command.FullName)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(command => command.UserName)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(command => command.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(256);

        RuleFor(command => command.Password)
            .NotEmpty()
            .MinimumLength(8);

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
