using API._ٌRequests;
using Application.Features.ProductUnits.Commands.CreateProductUnit;
using Application.Features.ProductUnits.Commands.DeactivateProductUnite;
using Application.Features.ProductUnits.Commands.RaactiveProductUnit;
using Application.Features.ProductUnits.Commands.UpdateProductUnit;
using Application.Features.ProductUnits.Queries.GetUnitByBarcode;
using Application.Features.ProductUnits.Queries.GetUnitProductById;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [Route("api/products/{productId}/units")] 
    [ApiController]
    public class ProductUnitsController : ControllerBase
    {
        private readonly IMediator _mediator;
        public ProductUnitsController(IMediator mediator) => _mediator = mediator;


        [HttpPost]
        [Authorize(Policy = "CREATE_PRODUCT_UNIT")]

        public async Task<IActionResult> CreateProductUnit(int productId, [FromBody] CreateUnitRequest request)
        {
            var command = new CreateProductUnitCommand(
                productId, request.UnitName, request.Barcode,
                request.PiecesPerUnit, request.CurrencyId, request.SalePrice
            );

            var result = await _mediator.Send(command);
            return Ok(new { Success = true, Data = result, Message = "تم إنشاء وحدة المنتج بنجاح." });
        }

        [HttpPut("{unitId}")]
        [Authorize(Policy = "UPDATE_PRODUCT_UNIT")]
        public async Task<IActionResult> UpdateProductUnit(int productId, int unitId, [FromBody] UpdateUnitRequest request)
        {
            var command = new UpdateProductUnitCommand(
                productId, 
                unitId,   
                request.UnitName,
                request.Barcode,
                request.PiecesPerUnit,
                request.CurrencyId,
                request.SalePrice
            );

            var result = await _mediator.Send(command);

            return Ok(new { Success = true, Data = result, Message = "تم تعديل وحدة المنتج بنجاح." });
        }

        [HttpDelete("{unitId}")]
        [Authorize(Policy = "DEACTIVATE_PRODUCT_UNIT")]
        public async Task<IActionResult> DeactivateProductUnit(int unitId)
        {
            var result = await _mediator.Send(new DeactivateProductUnitCommand(unitId));
            return Ok(new { Success = true, Data = result, Message = "تم إيقاف الوحدة بنجاح." });
        }

        [HttpPut("{unitId}/reactivate")]
        [Authorize(Policy = "REACTIVATE_PRODUCT_UNIT")]
        public async Task<IActionResult> ReactivateProductUnit(int unitId)
        {
            var result = await _mediator.Send(new ReactivateProductUnitCommand(unitId));
            return Ok(new { Success = true, Data = result, Message = "تم تفعيل الوحدة بنجاح." });
        }

        [HttpGet]
        [Authorize(Policy = "VIEW_PRODUCT_UNITS")]
        public async Task<IActionResult> GetUnitsByProductId(int productId)
        {
            var result = await _mediator.Send(new GetUnitsByProductIdQuery(productId));
            return Ok(new { Success = true, Data = result, Message = "تم جلب وحدات المنتج بنجاح." });
        }

        [HttpGet("barcode/{barcode}")]
        [Authorize(Policy = "SEARCH_UNIT_BY_BARCODE")]
        public async Task<IActionResult> GetUnitsByBarcode(string barcode)
        {
            var result = await _mediator.Send(new GetUnitByBarcodeQuery(barcode));
            return Ok(new { Success = true, Data = result, Message = "تم العثور على المنتج بنجاح." });
        }

    }
}