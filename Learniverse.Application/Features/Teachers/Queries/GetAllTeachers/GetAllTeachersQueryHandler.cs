using Learniverse.Application.Common.DTOs;
using Learniverse.Application.Common.Models;
using Learniverse.Application.Interfaces.Repositories;
using MediatR;
namespace Learniverse.Application.Features.Teachers.Queries.GetAllTeachers;
public sealed class GetAllTeachersQueryHandler : IRequestHandler<GetAllTeachersQuery, PagedResult<TeacherProfileDto>>
{
    private readonly ITeacherProfileRepository _repository;
    public GetAllTeachersQueryHandler(ITeacherProfileRepository repository) => _repository = repository;
    public Task<PagedResult<TeacherProfileDto>> Handle(GetAllTeachersQuery request, CancellationToken cancellationToken) => _repository.GetAllAsync(request.PageNumber, request.PageSize, cancellationToken);
}
