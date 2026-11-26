using Application.Features.ExpenseCategories.Commands.CreateExpenseCategory;
using Application.Features.ExpenseCategories.Commands.DeactivateExpenseCategory;
using Application.Features.ExpenseCategories.Commands.ReactivateExpenseCategory;
using Application.Features.ExpenseCategories.Commands.UpdateExpenseCategory;
using Application.Features.ExpenseCategories.Queries.GetExpenseCategories;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [Route("api/[controller]")]

    public class ExpenseCategoriesController : BaseApiController
    {
        private readonly IMediator _mediator;
        public ExpenseCategoriesController(IMediator mediator) => _mediator = mediator;

        [HttpGet]
        [Authorize(Policy = "VIEW_EXPENSE_CATEGORIES")]
        public async Task<IActionResult> GetAll([FromQuery] bool? isActive, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetExpenseCategoriesQuery(isActive), cancellationToken);
            return HandleResult(result);
        }

        [HttpPost]
        [Authorize(Policy = "CREATE_EXPENSE_CATEGORY")]
        public async Task<IActionResult> Create([FromBody] CreateExpenseCategoryRequest request, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new CreateExpenseCategoryCommand(request.Name, request.ParentCategoryId, request.IsTaxDeductible),
                cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}")]
        [Authorize(Policy = "UPDATE_EXPENSE_CATEGORY")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateExpenseCategoryRequest request, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new UpdateExpenseCategoryCommand(id, request.Name, request.ParentCategoryId, request.IsTaxDeductible),
                cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}/deactivate")]
        [Authorize(Policy = "DEACTIVATE_EXPENSE_CATEGORY")]
        public async Task<IActionResult> Deactivate(int id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new DeactivateExpenseCategoryCommand(id), cancellationToken);
            return HandleResult(result);
        }

        [HttpPut("{id:int}/reactivate")]
        [Authorize(Policy = "REACTIVATE_EXPENSE_CATEGORY")]
        public async Task<IActionResult> Reactivate(int id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new ReactivateExpenseCategoryCommand(id), cancellationToken);
            return HandleResult(result);
        }
    }

    public sealed record CreateExpenseCategoryRequest(string Name, int? ParentCategoryId = null, bool IsTaxDeductible = true);
    public sealed record UpdateExpenseCategoryRequest(string Name, int? ParentCategoryId, bool IsTaxDeductible);
}
