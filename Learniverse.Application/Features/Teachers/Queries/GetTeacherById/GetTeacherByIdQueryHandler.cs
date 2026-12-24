using Learniverse.Application.Common.DTOs;
using Learniverse.Application.Exceptions;
using Learniverse.Application.Interfaces.Repositories;
using MediatR;

namespace Learniverse.Application.Features.Teachers.Queries.GetTeacherById;

public sealed class GetTeacherByIdQueryHandler
    : IRequestHandler<GetTeacherByIdQuery, TeacherProfileDto>
{
    private readonly ITeacherProfileRepository _repository;

    public GetTeacherByIdQueryHandler(ITeacherProfileRepository repository)
    {
        _repository = repository;
    }

    public async Task<TeacherProfileDto> Handle(
        GetTeacherByIdQuery request,
        CancellationToken cancellationToken)
    {
        var profile = await _repository.GetByIdAsync(request.TeacherProfileId, cancellationToken)
            ?? throw new NotFoundException("TeacherProfile", request.TeacherProfileId);

        return new TeacherProfileDto(
            profile.Id,
            profile.UserId,
            profile.Specialization,
            profile.Bio,
            profile.ExperienceYears,
            profile.CreatedAtUtc,
            profile.UpdatedAtUtc);
    }
}
