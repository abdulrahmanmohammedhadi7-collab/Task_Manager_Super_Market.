using API.Requests;
using API.Requests.Categories;
using Application.Common.Models;
using Application.Features.Categories.Commands.CreateCategory;
using Application.Features.Categories.Commands.DeactivateCategory;
using Application.Features.Categories.Commands.ReactiveCategory;
using Application.Features.Categories.Commands.UpdateCategory;
using Application.Features.Categories.Queries.GetActiveRootCategories;
using Application.Features.Categories.Queries.GetActiveSubCategories;
using Application.Features.Categories.Queries.GetCategoryById;
using Application.Features.Categories.Queries.GetCategoryTrees;
using Application.Features.Categories.Queries.GetDeactivatedCategories;
using Application.Features.Categories.Queries.GetLeafCategories;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CategoriesController : ControllerBase
{
    private readonly IMediator _mediator;

    public CategoriesController( IMediator mediator)
        
    {
        _mediator = mediator;
    }

    [HttpPost]
    [Authorize(Policy = "CREATE_CATEGORY")]

    public async Task<IActionResult> CreateCategory([FromBody] CreateCategoryRequest request)
    {
        var command = new CreateCategoryCommand(request.Name, request.ParentCategoryId);
   
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
        }

        return StatusCode(result.StatusCode,new { Success = true, CategoryId = result.Data, Message = result.Message}); ;
    }


    [HttpPut("{id}")]
    [Authorize(Policy = "UPDATE_CATEGORY")]
    public async Task<IActionResult> UpdateCategory(int id, [FromBody] UpdateCategoryRequest request)
    {

        var command = new UpdateCategoryCommand(id, request.Name,request.ParentCategoryId );

        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
        }

        return StatusCode(result.StatusCode, new{ Success = true, Message = result.Message });
    }

    [Authorize(Policy = "REACTIVATE_CATEGORY")]
    [HttpPut("{id}/reactivate")]
    public async Task<IActionResult> ReactivateCategory(int id)
    {
        var command = new ReactivateCategoryCommand(id);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
        }
        return StatusCode(result.StatusCode, new { Success = true, Message = result.Message});
    }

    [Authorize(Policy = "DEACTIVATE_CATEGORY")]
    [HttpPut("{id}/deactivate")]
    public async Task<IActionResult> DeactivateCategory(int id)
    {
        var command = new DeactivateCategoryCommand(id);
        var result =  await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
        }
        return StatusCode(result.StatusCode,new { Success = true, Message = result.Message});
    }

    [Authorize(Policy = "GET_LEAF_CATEGORIES")]
    [HttpGet("leaf-nodes")]
    public async Task<IActionResult> GetLeafCategories()
    {
        var categories = await _mediator.Send(new GetLeafCategoriesQuery());
        return Ok(new { Success = true, Data = categories });
    }

    [Authorize(Policy = "GET_CATEGORY_TREE")]
    [HttpGet]
    public async Task<IActionResult> GetCategoryTree()
    {
        var tree = await _mediator.Send(new GetCategoryTreeQuery());
        return Ok(new { Success = true, Data = tree });
    }
    [Authorize(Policy = "GET_ACTIVE_ROOTS")]
    [HttpGet("active/roots")]
    public async Task<IActionResult> GetActiveRoots()
    {
        var categories = await _mediator.Send(new GetActiveRootCategoriesQuery());
        return Ok(new { Success = true, Data = categories });
    }

    [Authorize(Policy = "GET_ACTIVE_SUBS")]
    [HttpGet("{parentId}/active/subs")]
    public async Task<IActionResult> GetActiveSubs(int parentId)
    {
        var categories = await _mediator.Send(new GetActiveSubCategoriesQuery(parentId));
        return Ok(new { Success = true, Data = categories });
    }

    [Authorize(Policy = "GET_DEACTIVATED_CATEGORIES")]
    [HttpGet("deactivated")]
    public async Task<IActionResult> GetDeactivatedCategories()
    {
        var categories = await _mediator.Send(new GetDeactivatedCategoriesQuery());
        return Ok(new { Success = true, Data = categories });
    }

    [HttpGet("{id:int}")]
    [Authorize(Policy = "GET_CATEGORY_BY_ID")]
    public async Task<IActionResult> GetCategoryById(int id)
    {
        var query = new GetCategoryByIdQuery(id);

        var result = await _mediator.Send(query);

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
        }

        return StatusCode(result.StatusCode,new { Success = true, Data = result.Data, Message = result.Message });
    }
 

}