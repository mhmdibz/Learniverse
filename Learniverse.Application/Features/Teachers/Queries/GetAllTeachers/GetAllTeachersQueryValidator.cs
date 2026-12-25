using FluentValidation;

namespace Learniverse.Application.Features.Teachers.Queries.GetAllTeachers;

public sealed class GetAllTeachersQueryValidator : AbstractValidator<GetAllTeachersQuery>
{
    public GetAllTeachersQueryValidator()
    {
        RuleFor(query => query.PageNumber).GreaterThan(0);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 50);
    }
}
