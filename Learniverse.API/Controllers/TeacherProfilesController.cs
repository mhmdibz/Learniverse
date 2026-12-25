using Learniverse.Application.Common.DTOs;
using Learniverse.Application.Features.TeacherProfiles.Commands.UpdateMyTeacherProfile;
using Learniverse.Application.Features.TeacherProfiles.Queries.GetMyTeacherProfile;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Learniverse.API.Controllers;

[ApiController]
[Route("api/teacher-profile")]
[Authorize(Roles = "Instructor")]
public sealed class TeacherProfilesController : ControllerBase
{
    private readonly ISender _sender;

    public TeacherProfilesController(ISender sender)
    {
        _sender = sender;
    }

    [HttpGet("me")]
    [ProducesResponseType(typeof(GetMyTeacherProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> GetMe(CancellationToken cancellationToken)
    {
        var result = await _sender.Send(new GetMyTeacherProfileQuery(), cancellationToken);
        return result is null ? NoContent() : Ok(result);
    }

    [HttpPut("me")]
    [ProducesResponseType(typeof(TeacherProfileDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateMe(
        UpdateMyTeacherProfileCommand command,
        CancellationToken cancellationToken)
    {
        return Ok(await _sender.Send(command, cancellationToken));
    }
}
