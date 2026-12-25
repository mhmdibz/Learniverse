using Learniverse.Application.Interfaces.Common;
using Learniverse.Application.Interfaces.Repositories;
using MediatR;

namespace Learniverse.Application.Features.StudentProfiles.Queries.GetMyStudentProfile;

public sealed class GetMyStudentProfileQueryHandler
    : IRequestHandler<GetMyStudentProfileQuery, GetMyStudentProfileResponse?>
{
    private readonly IStudentProfileRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetMyStudentProfileQueryHandler(
        IStudentProfileRepository repository,
        ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public async Task<GetMyStudentProfileResponse?> Handle(
        GetMyStudentProfileQuery request,
        CancellationToken cancellationToken)
    {
        var profile = await _repository.GetByUserIdAsync(
            _currentUser.UserId,
            cancellationToken);

        return profile is null
            ? null
            : new GetMyStudentProfileResponse(
                profile.Id,
                profile.UserId,
                profile.Bio,
                profile.AvatarUrl,
                profile.CreatedAtUtc,
                profile.UpdatedAtUtc);
    }
}
