using Learniverse.Application.Common.DTOs;
using Learniverse.Application.Features.Instructor.Queries.GetCourseStudents;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Learniverse.API.Controllers;

[ApiController]
[Route("api/instructor/courses")]
[Authorize(Roles = "Instructor,Admin")]
public sealed class InstructorCoursesController : ControllerBase
{
    private readonly ISender _sender;

    public InstructorCoursesController(ISender sender)
    {
        _sender = sender;
    }

    [HttpGet("{courseId:guid}/students")]
    [ProducesResponseType(typeof(IReadOnlyList<InstructorStudentDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStudents(
        Guid courseId,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _sender.Send(
            new GetCourseStudentsQuery(courseId, pageNumber, pageSize),
            cancellationToken));
    }
}
