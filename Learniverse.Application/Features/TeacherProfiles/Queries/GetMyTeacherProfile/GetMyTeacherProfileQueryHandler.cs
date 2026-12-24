using Learniverse.Application.Interfaces.Common;
using Learniverse.Application.Interfaces.Repositories;
using MediatR;

namespace Learniverse.Application.Features.TeacherProfiles.Queries.GetMyTeacherProfile;

public sealed class GetMyTeacherProfileQueryHandler
    : IRequestHandler<GetMyTeacherProfileQuery, GetMyTeacherProfileResponse?>
{
    private readonly ITeacherProfileRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetMyTeacherProfileQueryHandler(
        ITeacherProfileRepository repository,
        ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public async Task<GetMyTeacherProfileResponse?> Handle(
        GetMyTeacherProfileQuery request,
        CancellationToken cancellationToken)
    {
        var profile = await _repository.GetByUserIdAsync(
            _currentUser.UserId,
            cancellationToken);

        return profile is null
            ? null
            : new GetMyTeacherProfileResponse(
                profile.Id,
                profile.UserId,
                profile.Specialization,
                profile.Bio,
                profile.ExperienceYears,
                profile.CreatedAtUtc,
                profile.UpdatedAtUtc);
    }
}
