using Learniverse.Application.Interfaces.Identity;
using Learniverse.Application.Interfaces.Repositories;
using Learniverse.Domain.Entities;
using Learniverse.Application.Interfaces.Common;
using MediatR;

namespace Learniverse.Application.Features.Teachers.Commands.CreateTeacher;

public sealed class CreateTeacherCommandHandler
    : IRequestHandler<CreateTeacherCommand, CreateTeacherResponse>
{
    private readonly IIdentityService _identityService;
    private readonly ITeacherProfileRepository _teacherProfileRepository;
    private readonly IUnitOfWork _unitOfWork;

    public CreateTeacherCommandHandler(
        IIdentityService identityService,
        ITeacherProfileRepository teacherProfileRepository,
        IUnitOfWork unitOfWork)
    {
        _identityService = identityService;
        _teacherProfileRepository = teacherProfileRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<CreateTeacherResponse> Handle(
        CreateTeacherCommand request,
        CancellationToken cancellationToken)
    {
        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        var transactionCompleted = false;
        try
        {
        var registration = await _identityService.CreateInstructorUserAsync(
            request.FullName,
            request.UserName,
            request.Email,
            request.Password,
            cancellationToken);

        if (!registration.Succeeded)
            throw new InvalidOperationException(string.Join(" ", registration.Errors));

        var profile = TeacherProfile.Create(
            registration.UserId!,
            request.Specialization,
            request.Bio,
            request.ExperienceYears);

        await _teacherProfileRepository.AddAsync(profile, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _unitOfWork.CommitTransactionAsync(cancellationToken);
        transactionCompleted = true;

        return new CreateTeacherResponse(
            registration.UserId!,
            profile.Id,
            request.FullName,
            request.UserName,
            request.Email,
            request.Specialization,
            request.Bio,
            request.ExperienceYears);
        }
        catch
        {
            if (!transactionCompleted)
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
    }
}
