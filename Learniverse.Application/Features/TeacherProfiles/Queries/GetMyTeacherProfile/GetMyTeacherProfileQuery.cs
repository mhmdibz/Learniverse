using Learniverse.Application.Common.DTOs;
using MediatR;

namespace Learniverse.Application.Features.TeacherProfiles.Queries.GetMyTeacherProfile;

public sealed record GetMyTeacherProfileQuery : IRequest<GetMyTeacherProfileResponse?>;
