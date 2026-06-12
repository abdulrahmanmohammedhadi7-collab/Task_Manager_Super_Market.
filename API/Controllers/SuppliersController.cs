using API._ٌRequests;
using Application.Features.Suppliers.Commands.CreateSuppliers;
using Application.Features.Suppliers.Commands.DeactivateSuppliers;
using Application.Features.Suppliers.Commands.ReactivateSuppliers;
using Application.Features.Suppliers.Commands.UpdateSuppliers;
using Application.Features.Suppliers.Queries.GetAllSuppliers;
using Application.Features.Suppliers.Queries.GetSupplierBalances;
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
        var result = await _mediator.Send(new CreateSupplierCommand(request.Name, request.Phone, request.Notes));
        return Ok(new { Success = true, Data = result, Message = "تم إنشاء المورد بنجاح." });
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "UPDATE_SUPPLIER")]
    public async Task<IActionResult> UpdateSupplier(int id, [FromBody] UpdateSupplierRequest request)
    {
        var result = await _mediator.Send(new UpdateSupplierCommand(id, request.Name, request.Phone, request.Notes));
        return Ok(new { Success = true, Data = result, Message = "تم تعديل المورد بنجاح." });
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "DEACTIVATE_SUPPLIER")]
    public async Task<IActionResult> DeactivateSupplier(int id)
    {
        var result = await _mediator.Send(new DeactivateSupplierCommand(id));
        return Ok(new { Success = true, Data = result, Message = "تم إيقاف المورد بنجاح." });
    }

    [HttpPut("{id}/reactivate")]
    [Authorize(Policy = "REACTIVATE_SUPPLIER")]
    public async Task<IActionResult> ReactivateSupplier(int id)
    {
        var command = new ReactivateSupplierCommand(id);
        await _mediator.Send(command);

        return Ok(new { Success = true, Data = "تم إعادة تفعيل المورد بنجاح." });
    }


    [HttpGet("balances")]
    [Authorize(Policy = "VIEW_SUPPLIER_BALANCES")]
    public async Task<IActionResult> GetSupplierBalances()
    {
        var query = new GetSupplierBalancesQuery();

        var result = await _mediator.Send(query);

        return Ok(new { Success = true, Data = result });
    }

    [Authorize(Policy = "VIEW_SUPPLIERS")]
    [HttpGet]
    public async Task<IActionResult> GetSuppliers()
    {
        var query = new GetSuppliersQuery();
        var suppliers = await _mediator.Send(query);

        return Ok(new { Success = true, Data = suppliers });
    }


    [HttpGet("{id}")]
    [Authorize(Policy = "VIEW_SUPPLIER_BY_ID")]
    public async Task<IActionResult> GetById(int id)
    {
        var query = new GetSupplierByIdQuery(id);
        var result = await _mediator.Send(query);

        return Ok(new { Success = true, Data = result, Message = "تم جلب تفاصيل المورد بنجاح." });
    }
}
