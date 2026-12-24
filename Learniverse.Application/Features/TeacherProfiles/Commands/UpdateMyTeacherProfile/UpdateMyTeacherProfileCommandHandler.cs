using Learniverse.Application.Common.DTOs;
using Learniverse.Application.Interfaces.Common;
using Learniverse.Application.Interfaces.Repositories;
using Learniverse.Domain.Entities;
using MediatR;

namespace Learniverse.Application.Features.TeacherProfiles.Commands.UpdateMyTeacherProfile;

public sealed class UpdateMyTeacherProfileCommandHandler
    : IRequestHandler<UpdateMyTeacherProfileCommand, TeacherProfileDto>
{
    private readonly ITeacherProfileRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateMyTeacherProfileCommandHandler(
        ITeacherProfileRepository repository,
        ICurrentUserService currentUser,
        IUnitOfWork unitOfWork)
    {
        _repository = repository;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<TeacherProfileDto> Handle(
        UpdateMyTeacherProfileCommand request,
        CancellationToken cancellationToken)
    {
        var profile = await _repository.GetByUserIdAsync(
            _currentUser.UserId,
            cancellationToken);

        if (profile is null)
        {
            profile = TeacherProfile.Create(
                _currentUser.UserId,
                request.Specialization,
                request.Bio,
                request.ExperienceYears);

            await _repository.AddAsync(profile, cancellationToken);
        }
        else
        {
            profile.UpdateProfile(
                request.Specialization,
                request.Bio,
                request.ExperienceYears);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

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
