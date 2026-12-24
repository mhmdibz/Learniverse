using Learniverse.Application.Features.Teachers.Commands.CreateTeacher;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Learniverse.API.Controllers;

[ApiController]
[Route("api/admin/teachers")]
[Authorize(Roles = "Admin")]
public sealed class AdminTeachersController : ControllerBase
{
    private readonly ISender _sender;

    public AdminTeachersController(ISender sender)
    {
        _sender = sender;
    }

    [HttpPost]
    [ProducesResponseType(typeof(CreateTeacherResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(
        CreateTeacherCommand command,
        CancellationToken cancellationToken)
    {
        var response = await _sender.Send(command, cancellationToken);

        return CreatedAtAction(
            nameof(Create),
            new { teacherId = response.TeacherProfileId },
            response);
    }
}
