using Learniverse.Application.Common.DTOs;
using Learniverse.Application.Interfaces.Repositories;
using MediatR;
namespace Learniverse.Application.Features.Teachers.Queries.GetAllTeachers;
public sealed class GetAllTeachersQueryHandler : IRequestHandler<GetAllTeachersQuery, IReadOnlyList<TeacherProfileDto>>
{
    private readonly ITeacherProfileRepository _repository;
    public GetAllTeachersQueryHandler(ITeacherProfileRepository repository) => _repository = repository;
    public Task<IReadOnlyList<TeacherProfileDto>> Handle(GetAllTeachersQuery request, CancellationToken cancellationToken) => _repository.GetAllAsync(cancellationToken);
}
