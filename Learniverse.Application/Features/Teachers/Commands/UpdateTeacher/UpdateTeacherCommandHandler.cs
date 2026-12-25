using Learniverse.Application.Common.DTOs;
using Learniverse.Application.Exceptions;
using Learniverse.Application.Interfaces.Common;
using Learniverse.Application.Interfaces.Repositories;
using MediatR;

namespace Learniverse.Application.Features.Teachers.Commands.UpdateTeacher;

public sealed class UpdateTeacherCommandHandler
    : IRequestHandler<UpdateTeacherCommand, TeacherProfileDto>
{
    private readonly ITeacherProfileRepository _repository;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateTeacherCommandHandler(
        ITeacherProfileRepository repository,
        IUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<TeacherProfileDto> Handle(
        UpdateTeacherCommand request,
        CancellationToken cancellationToken)
    {
        var profile = await _repository.GetByIdAsync(request.TeacherProfileId, cancellationToken)
            ?? throw new NotFoundException("TeacherProfile", request.TeacherProfileId);

        profile.UpdateProfile(request.Specialization, request.Bio, request.ExperienceYears);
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
