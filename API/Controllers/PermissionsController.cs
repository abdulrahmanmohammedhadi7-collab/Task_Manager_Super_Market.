using Application.Features.Permissions.Queries.GetPermissionsTree;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "VIEW_SECURITY_TREE")] 
public class PermissionsController : ControllerBase
{
    private readonly IMediator _mediator;
    public PermissionsController(IMediator mediator) => _mediator = mediator;

    [HttpGet("tree")]
    public async Task<IActionResult> GetPermissionsTree()
    {
        var query = new GetPermissionsTreeQuery();
        var result = await _mediator.Send(query);

        return Ok(new { Success = true, Data = result });
    }
}