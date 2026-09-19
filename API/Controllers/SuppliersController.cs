using API._ٌRequests;
using API.Requests;
using Application.Features.OpeningBalances.Commands.CreateOpeningBalance;
using Application.Features.OpeningBalances.Commands.DeactivateOpeningBalance;
using Application.Features.OpeningBalances.Commands.UpdateOpeningBalance;
using Application.Features.Suppliers.Commands.CreateSuppliers;
using Application.Features.Suppliers.Commands.DeactivateSuppliers;
using Application.Features.Suppliers.Commands.ReactivateSuppliers;
using Application.Features.Suppliers.Commands.UpdateSuppliers;
using Application.Features.Suppliers.Queries.GetAllSuppliers;
using Application.Features.Suppliers.Queries.GetSupplierByIdQuery;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
[Route("api/[controller]")]
[ApiController]
public class SuppliersController : ControllerBase
{
    private readonly IMediator _mediator;
    public SuppliersController(IMediator mediator) => _mediator = mediator;


    [HttpPost]
    [Authorize(Policy = "CREATE_SUPPLIER")]
    public async Task<IActionResult> CreateSupplier([FromBody] CreateSupplierRequest request)
    {
        var result = await _mediator.Send(new CreateSupplierCommand(request.Name, request.Phone, request.Notes, request.DefaultCurrencyId));

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
        }


        return StatusCode(result.StatusCode, new { Success = true, Data = result.Data ,Message = result.Message });

    }

    [HttpPut("{id}")]
    [Authorize(Policy = "UPDATE_SUPPLIER")]
    public async Task<IActionResult> UpdateSupplier(int id, [FromBody] UpdateSupplierRequest request)
    {
        var result = await _mediator.Send(new UpdateSupplierCommand(id, request.Name, request.Phone, request.Notes, request.DefaultCurrencyId));

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
        }


        return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });
    }

    [HttpPut("{id}/deactivate")]
    [Authorize(Policy = "DEACTIVATE_SUPPLIER")]
    public async Task<IActionResult> DeactivateSupplier(int id)
    {
        var result = await _mediator.Send(new DeactivateSupplierCommand(id));

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
        }


        return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });

    }

    [HttpPut("{id}/reactivate")]
    [Authorize(Policy = "REACTIVATE_SUPPLIER")]
    public async Task<IActionResult> ReactivateSupplier(int id)
    {
       var result = await _mediator.Send(new ReactivateSupplierCommand(id));

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
        }


        return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });

    }

    [Authorize(Policy = "VIEW_SUPPLIERS")]
    [HttpGet]
    public async Task<IActionResult> GetSuppliers()
    {
        var query = new GetSuppliersQuery();
        var suppliers = await _mediator.Send(query);

        return Ok(new { Success = true, Data = suppliers });
    }


    [HttpGet("{id:int}")]
    [Authorize(Policy = "VIEW_SUPPLIER_BY_ID")]
    public async Task<IActionResult> GetById(int id)
    {
        var result = await _mediator.Send(new GetSupplierByIdQuery(id));

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
        }


        return StatusCode(result.StatusCode, new { Success = true, Data = result.Data ,Message = result.Message });

    }


    // ==========================================
    // 2️⃣ عمليات الأرصدة الافتتاحية للمورد (Nested Resources)
    // ==========================================

    [HttpPost("{id:int}/opening-balances")]
    [Authorize(Policy = "ADD_OPENING_BALANCE")]
    public async Task<IActionResult> AddOpeningBalance(int id, [FromBody] CreateOpeningBalanceRequest request)
    {
        // 🌟 نمرر المورد ونجعل العميل Null إجبارياً
        var command = new CreateOpeningBalanceCommand(SupplierId: id, CustomerId: null, request.CurrencyId, request.Amount);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
        }

        return StatusCode(result.StatusCode, new { Success = true, Data = result.Data, Message = result.Message });
    }

    [HttpPut("{id:int}/opening-balances/{balanceId:int}")]
    [Authorize(Policy = "UPDATE_OPENING_BALANCE")]
    public async Task<IActionResult> UpdateOpeningBalance(int id, int balanceId, [FromBody] UpdateOpeningBalanceRequest request)
    {
        var command = new UpdateOpeningBalanceCommand(balanceId, request.Amount);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
        }

        return StatusCode(result.StatusCode, new { Success = true, Data = result.Data, Message = result.Message });
    }

    [HttpPut("{id:int}/opening-balances/{balanceId:int}/deactivate")]
    [Authorize(Policy = "DEACTIVATE_OPENING_BALANCE")]
    public async Task<IActionResult> DeactivateOpeningBalance(int id, int balanceId)
    {
        var command = new DeactivateOpeningBalanceCommand(balanceId);
        var result = await _mediator.Send(command);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
        }

        return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });
    }
}
