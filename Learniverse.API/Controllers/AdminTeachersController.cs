using Learniverse.Application.Features.Teachers.Commands.CreateTeacher;
using Learniverse.Application.Features.Teachers.Commands.UpdateTeacher;
using Learniverse.Application.Features.Teachers.Queries.GetTeacherById;
using Learniverse.Application.Features.Teachers.Queries.GetAllTeachers;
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

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await _sender.Send(new GetAllTeachersQuery(pageNumber, pageSize), cancellationToken));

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

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        return Ok(await _sender.Send(
            new GetTeacherByIdQuery(id),
            cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        UpdateTeacherCommand command,
        CancellationToken cancellationToken)
    {
        if (id != command.TeacherProfileId)
            return BadRequest("The route id does not match the profile id.");

        return Ok(await _sender.Send(command, cancellationToken));
    }
}
