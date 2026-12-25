using FluentValidation;

namespace Learniverse.Application.Features.Instructor.Queries.GetCourseStudents;

public sealed class GetCourseStudentsQueryValidator : AbstractValidator<GetCourseStudentsQuery>
{
    public GetCourseStudentsQueryValidator()
    {
        RuleFor(query => query.CourseId).NotEmpty();
        RuleFor(query => query.PageNumber).GreaterThan(0);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 50);
    }
}
