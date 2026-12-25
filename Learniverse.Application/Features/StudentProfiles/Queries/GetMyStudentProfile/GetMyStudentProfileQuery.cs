using Learniverse.Application.Common.DTOs;
using MediatR;

namespace Learniverse.Application.Features.StudentProfiles.Queries.GetMyStudentProfile;

public sealed record GetMyStudentProfileQuery : IRequest<GetMyStudentProfileResponse?>;
