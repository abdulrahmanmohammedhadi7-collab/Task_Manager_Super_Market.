using API.Requests.Products;
using Application.Features.Products.Commands.CreateProducts;
using Application.Features.Products.Commands.DeactivateProducts;
using Application.Features.Products.Commands.ReactiveateProducts;
using Application.Features.Products.Commands.UpdateProducts;
using Application.Features.Products.ProductUnits.Commands.CreateProductUnit;
using Application.Features.Products.ProductUnits.Commands.DeactivateProductUnite;
using Application.Features.Products.ProductUnits.Commands.RaactiveProductUnit;
using Application.Features.Products.ProductUnits.Commands.UpdateProductUnit;
using Application.Features.Products.ProductUnits.Queries.GetUnitByBarcode;
using Application.Features.Products.ProductUnits.Queries.GetUnitPriceHistories;
using Application.Features.Products.ProductUnits.Queries.GetUnitsProductById;
using Application.Features.Products.Queries.GetLowStockProducts;
using Application.Features.Products.Queries.GetProductById;
using Application.Features.Products.Queries.GetQuickItems;
using Application.Features.Products.Queries.SearchProductsAdmin;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [Route("api/[controller]")]
    public class ProductsController : BaseApiController
    {
        private readonly IMediator _mediator;
        public ProductsController(IMediator mediator) => _mediator = mediator;

        //================== Product Core (المنتج الأساسي) ==================

        [HttpPost]
        [Authorize(Policy = "CREATE_PRODUCT")]
        public async Task<IActionResult> CreateProduct([FromBody] CreateProductRequest request)
        {
            var units = request.Units
                .Select(u => new CreateProductInitialUnitDto(
                    u.UnitName,u.Barcode,u.PiecesPerUnit,
                    u.CurrencyId,u.SalePrice,u.InitialCostYER
                ))
                .ToList();

            var command = new CreateProductCommand(
                request.Name,request.CategoryId,request.SupplierId,
                request.TaxClassId,request.MinStockLevel,request.ImagePath,
                request.IsReturnable, request.IsQuickItem, units
            );

            var result = await _mediator.Send(command);

            return HandleResult(result);

        }

        [HttpPut("{id:int}")]
        [Authorize(Policy = "UPDATE_PRODUCT")]
        public async Task<IActionResult> UpdateProduct(int id, [FromBody] UpdateProductRequest request)
        {
            var command = new UpdateProductCommand(id, request.Name, request.CategoryId, request.SupplierId, request.TaxClassId, request.MinStockLevel, request.ImagePath, request.IsReturnable, request.IsQuickItem);
            var result = await _mediator.Send(command);

            return HandleResult(result);

        }

        [HttpPut("{id:int}/deactivate")]
        [Authorize(Policy = "DEACTIVATE_PRODUCT")]
        public async Task<IActionResult> DeactivateProduct(int id)
        {
            var command = new DeactivateProductCommand(id);
            var result = await _mediator.Send(command);

            return HandleResult(result);

        }

        [HttpPut("{id:int}/reactivate")]
        [Authorize(Policy = "REACTIVATE_PRODUCT")]
        public async Task<IActionResult> ReactivateProduct(int id)
        {
            var command = new ReactivateProductCommand(id);
            var result = await _mediator.Send(command);

            return HandleResult(result);

        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "VIEW_PRODUCT_BY_ID")]
        public async Task<IActionResult> GetProductById(int id)
        {
            var result = await _mediator.Send(new GetProductByIdQuery(id));

            return HandleResult(result);

        }

        [HttpGet("search")]
        [Authorize(Policy = "MANAGE_PRODUCTS_SEARCH")]
        public async Task<IActionResult> LoadAndSearchProducts([FromQuery] LoadAndSearchProducts request)
        {
            var query = new LoadAndSearchProductsQuery(request.SearchTerm, request.CategoryId , request.SupplierId, request.IsActive, request.PageNumber, request.PageSize);
            var result = await _mediator.Send(query);
            return HandleResult(result);
        }

        [HttpGet("quick-items")]
        [Authorize(Policy = "VIEW_QUICK_ITEMS")]
        public async Task<IActionResult> GetQuickItems()
        {
            var result = await _mediator.Send(new GetQuickItemsQuery());
            return HandleResult(result);
        }

        [HttpGet("low-stock")]
        [Authorize(Policy = "VIEW_LOW_STOCK")]
        public async Task<IActionResult> GetLowStock()
        {
            var result = await _mediator.Send(new GetLowStockProductsQuery());
            return HandleResult(result);
        }

        // ================== Product Units (وحدات المنتج) ==================

        [HttpPost("{productId:int}/units")]
        [Authorize(Policy = "CREATE_PRODUCT_UNIT")]
        public async Task<IActionResult> CreateProductUnit(int productId, [FromBody] CreateProductUnitRequest request)
        {
            var command = new CreateProductUnitCommand(productId, request.UnitName, request.Barcode, request.PiecesPerUnit, request.CurrencyId, request.SalePrice);
            var result = await _mediator.Send(command);
            return HandleResult(result);

        }

        [HttpPut("{productId:int}/units/{unitId:int}")]
        [Authorize(Policy = "UPDATE_PRODUCT_UNIT")]
        public async Task<IActionResult> UpdateProductUnit(int productId, int unitId, [FromBody] Requests.Products.UpdateProductUnitRequest request)
        {
            var command = new UpdateProductUnitCommand(unitId, productId, request.UnitName, request.Barcode, request.PiecesPerUnit, request.CurrencyId, request.SalePrice);
            var result = await _mediator.Send(command);
            return HandleResult(result);

        }

        [HttpPut("units/{unitId:int}/deactivate")] // 💡 لا نحتاج ProductId כאن لأن الـ UnitId كافٍ להـ Soft Delete
        [Authorize(Policy = "DEACTIVATE_PRODUCT_UNIT")]
        public async Task<IActionResult> DeactivateProductUnit(int unitId)
        {
            var result = await _mediator.Send(new DeactivateProductUnitCommand(unitId));

             return HandleResult(result);

        }

        [HttpPut("units/{unitId:int}/reactivate")]
        [Authorize(Policy = "REACTIVATE_PRODUCT_UNIT")]
        public async Task<IActionResult> ReactivateProductUnit(int unitId)
        {
            var result = await _mediator.Send(new ReactivateProductUnitCommand(unitId));

            return HandleResult(result);

        }

        [HttpGet("{productId:int}/units")]
        [Authorize(Policy = "VIEW_UNITS_BY_PRODUVT_ID")]
        public async Task<IActionResult> GetUnitsByProductId(int productId)
        {
            var result = await _mediator.Send(new GetUnitsByProductIdQuery(productId));
            return HandleResult(result);
        }

        [HttpGet("barcode/{barcode}")]
        [Authorize(Policy = "VIEW_UNIT_BY_BARCODE")]
        public async Task<IActionResult> GetUnitsByBarcode(string barcode)
        {
            var result = await _mediator.Send(new GetUnitByBarcodeQuery(barcode));
            return HandleResult(result);
        }


        [HttpGet("units/{unitId:int}/price-history")]
        [Authorize(Policy = "VIEW_PRODUCT_UNITS_PRICE_HISTORY")]
        public async Task<IActionResult> GetUnitPriceHistory(int unitId)
        {
            var query = new GetUnitPriceHistoryQuery(unitId);

            var result = await _mediator.Send(query);

            return HandleResult(result);

        }




    }
}