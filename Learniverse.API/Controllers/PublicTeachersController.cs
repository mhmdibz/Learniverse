using Learniverse.Application.Common.DTOs;
using Learniverse.Application.Features.Teachers.Queries.GetTeacherById;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Learniverse.API.Controllers;

[ApiController]
[Route("api/teachers")]
public sealed class PublicTeachersController : ControllerBase
{
    private readonly ISender _sender;

    public PublicTeachersController(ISender sender)
    {
        _sender = sender;
    }

    [HttpGet("{id:guid}/profile")]
    [ProducesResponseType(typeof(PublicTeacherProfileDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetProfile(Guid id, CancellationToken cancellationToken)
    {
        var profile = await _sender.Send(new GetTeacherByIdQuery(id), cancellationToken);

        return Ok(new PublicTeacherProfileDto(
            profile.Id,
            profile.Specialization,
            profile.Bio,
            profile.ExperienceYears,
            profile.CreatedAtUtc));
    }
}
