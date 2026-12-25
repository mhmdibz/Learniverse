using Learniverse.Application.Common.DTOs;
using Learniverse.Application.Features.StudentProfiles.Commands.UpdateMyStudentProfile;
using Learniverse.Application.Features.StudentProfiles.Queries.GetMyStudentProfile;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Learniverse.API.Controllers;

[ApiController]
[Route("api/student-profile")]
[Authorize(Roles = "Student")]
public sealed class StudentProfilesController : ControllerBase
{
    private readonly ISender _sender;

    public StudentProfilesController(ISender sender)
    {
        _sender = sender;
    }

    [HttpGet("me")]
    [ProducesResponseType(typeof(GetMyStudentProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> GetMe(CancellationToken cancellationToken)
    {
        var result = await _sender.Send(new GetMyStudentProfileQuery(), cancellationToken);
        return result is null ? NoContent() : Ok(result);
    }

    [HttpPut("me")]
    [ProducesResponseType(typeof(StudentProfileDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateMe(
        UpdateMyStudentProfileCommand command,
        CancellationToken cancellationToken)
    {
        return Ok(await _sender.Send(command, cancellationToken));
    }
}
