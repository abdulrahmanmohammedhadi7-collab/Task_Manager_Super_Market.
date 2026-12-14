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

[Route("api/[controller]")]
public class CategoriesController : BaseApiController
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

        return HandleResult(result);

    }


    [HttpPut("{id:int}")]
    [Authorize(Policy = "UPDATE_CATEGORY")]
    public async Task<IActionResult> UpdateCategory(int id, [FromBody] UpdateCategoryRequest request)
    {

        var command = new UpdateCategoryCommand(id, request.Name,request.ParentCategoryId );
        var result = await _mediator.Send(command);

        return HandleResult(result);
    }

    [Authorize(Policy = "REACTIVATE_CATEGORY")]
    [HttpPut("{id:int}/reactivate")]
    public async Task<IActionResult> ReactivateCategory(int id)
    {
        var command = new ReactivateCategoryCommand(id);
        var result = await _mediator.Send(command);

        return HandleResult(result);
    }

    [Authorize(Policy = "DEACTIVATE_CATEGORY")]
    [HttpPut("{id:int}/deactivate")]
    public async Task<IActionResult> DeactivateCategory(int id)
    {
        var command = new DeactivateCategoryCommand(id);
        var result =  await _mediator.Send(command);

        return HandleResult(result);
    }

    [Authorize(Policy = "VIEW_LEAF_CATEGORIES")]
    [HttpGet("leaf-nodes")]
    public async Task<IActionResult> GetLeafCategories()
    {
        var result = await _mediator.Send(new GetLeafCategoriesQuery());
          return HandleResult(result);
    }

    [Authorize(Policy = "VIEW_CATEGORY_TREE")]
    [HttpGet]
    public async Task<IActionResult> GetCategoryTree()
    {
        var result = await _mediator.Send(new GetCategoryTreeQuery());
        return HandleResult(result);
    }
    [Authorize(Policy = "VIEW_ACTIVE_ROOTS")]
    [HttpGet("active/roots")]
    public async Task<IActionResult> GetActiveRoots()
    {
        var result = await _mediator.Send(new GetActiveRootCategoriesQuery());
        return HandleResult(result);
    }

    [Authorize(Policy = "VIEW_ACTIVE_SUBS")]
    [HttpGet("{parentId:int}/active/subs")]
    public async Task<IActionResult> GetActiveSubs(int parentId)
    {
        var result = await _mediator.Send(new GetActiveSubCategoriesQuery(parentId));
        return HandleResult(result);
    }

    [Authorize(Policy = "VIEW_DEACTIVATED_CATEGORIES")]
    [HttpGet("deactivated")]
    public async Task<IActionResult> GetDeactivatedCategories()
    {
        var result = await _mediator.Send(new GetDeactivatedCategoriesQuery());
        return HandleResult(result);
    }

    [HttpGet("{id:int}")]
    [Authorize(Policy = "VIEW_CATEGORY_BY_ID")]
    public async Task<IActionResult> GetCategoryById(int id)
    {
        var query = new GetCategoryByIdQuery(id);
        var result = await _mediator.Send(query);
        return HandleResult(result);
    }
 

}