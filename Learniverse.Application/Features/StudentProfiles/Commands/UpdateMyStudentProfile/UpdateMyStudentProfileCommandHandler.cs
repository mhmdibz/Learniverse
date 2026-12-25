using Learniverse.Application.Common.DTOs;
using Learniverse.Application.Interfaces.Common;
using Learniverse.Application.Interfaces.Repositories;
using Learniverse.Domain.Entities;
using MediatR;

namespace Learniverse.Application.Features.StudentProfiles.Commands.UpdateMyStudentProfile;

public sealed class UpdateMyStudentProfileCommandHandler
    : IRequestHandler<UpdateMyStudentProfileCommand, StudentProfileDto>
{
    private readonly IStudentProfileRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateMyStudentProfileCommandHandler(
        IStudentProfileRepository repository,
        ICurrentUserService currentUser,
        IUnitOfWork unitOfWork)
    {
        _repository = repository;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<StudentProfileDto> Handle(
        UpdateMyStudentProfileCommand request,
        CancellationToken cancellationToken)
    {
        var profile = await _repository.GetByUserIdAsync(
            _currentUser.UserId,
            cancellationToken);

        if (profile is null)
        {
            profile = StudentProfile.Create(
                _currentUser.UserId,
                request.Bio,
                request.AvatarUrl);

            await _repository.AddAsync(profile, cancellationToken);
        }
        else
        {
            profile.Update(request.Bio, request.AvatarUrl);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new StudentProfileDto(
            profile.Id,
            profile.UserId,
            profile.Bio,
            profile.AvatarUrl,
            profile.CreatedAtUtc,
            profile.UpdatedAtUtc);
    }
}
