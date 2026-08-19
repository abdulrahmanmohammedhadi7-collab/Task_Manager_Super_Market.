using API._ٌRequests;
using Application.Features.Products.Commands.CreateProducts;
using Application.Features.Products.Commands.DeactivateProducts;
using Application.Features.Products.Commands.ReactiveateProducts;
using Application.Features.Products.Commands.UpdateProducts;
using Application.Features.Products.ProductUnits.Commands.CreateProductUnit;
using Application.Features.Products.ProductUnits.Commands.DeactivateProductUnite;
using Application.Features.Products.ProductUnits.Commands.RaactiveProductUnit;
using Application.Features.Products.ProductUnits.Commands.UpdateProductUnit;
using Application.Features.Products.ProductUnits.Queries.GetUnitByBarcode;
using Application.Features.Products.ProductUnits.Queries.GetUnitsProductById;
using Application.Features.Products.Queries.GetActiveProductsByCategory;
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
    [ApiController]
    public class ProductsController : ControllerBase
    {
        private readonly IMediator _mediator;
        public ProductsController(IMediator mediator) => _mediator = mediator;

        //================== Product Core (المنتج الأساسي) ==================

        [HttpPost]
        [Authorize(Policy = "CREATE_PRODUCT")]
        public async Task<IActionResult> CreateProduct([FromBody] CreateProductRequest request)
        {
            var command = new CreateProductCommand(request.Name, request.CategoryId, request.SupplierId, request.TaxClassId, request.MinStockLevel, request.ImagePath, request.IsReturnable, request.IsQuickItem);
            var result = await _mediator.Send(command);

            if (!result.IsSuccess) return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            return StatusCode(result.StatusCode, new { Success = true, Data = result.Data, Message = result.Message });
        }

        [HttpPut("{id:int}")]
        [Authorize(Policy = "UPDATE_PRODUCT")]
        public async Task<IActionResult> UpdateProduct(int id, [FromBody] UpdateProductRequest request)
        {
            var command = new UpdateProductCommand(id, request.Name, request.CategoryId, request.SupplierId, request.TaxClassId, request.MinStockLevel, request.ImagePath, request.IsReturnable, request.IsQuickItem);
            var result = await _mediator.Send(command);

            if (!result.IsSuccess) return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });
        }

        [HttpPut("{id:int}/deactivate")]
        [Authorize(Policy = "DEACTIVATE_PRODUCT")]
        public async Task<IActionResult> DeactivateProduct(int id)
        {
            var command = new DeactivateProductCommand(id);
            var result = await _mediator.Send(command);

            if (!result.IsSuccess) return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });
        }

        [HttpPut("{id:int}/reactivate")]
        [Authorize(Policy = "REACTIVATE_PRODUCT")]
        public async Task<IActionResult> ReactivateProduct(int id)
        {
            var command = new ReactivateProductCommand(id);
            var result = await _mediator.Send(command);

            if (!result.IsSuccess) return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = "GET_PRODUCT-BY_ID")]
        public async Task<IActionResult> GetProductById(int id)
        {
            var result = await _mediator.Send(new GetProductByIdQuery(id));

            if (!result.IsSuccess) return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            return StatusCode(result.StatusCode, new { Success = true, Data = result.Data, Message = result.Message });
        }

        [HttpGet("search")]
        [Authorize(Policy = "MANAGE_PRODUCTS_SEARCH")]
        public async Task<IActionResult> SearchAdmin([FromQuery] SearchProductsRequest request)
        {
            var query = new SearchProductsAdminQuery(request.SearchTerm, request.SupplierId, request.IsActive, request.PageNumber, request.PageSize);
            var result = await _mediator.Send(query);
            return Ok(new { Success = true, Data = result, Message = "تم البحث بنجاح." });
        }

        [HttpGet("category/{categoryId:int}/active")]
        [Authorize(Policy = "VIEW_ACTIVE_PRODUCT_BY_CATEGORY")]
        public async Task<IActionResult> GetActiveProductsByCategory(int categoryId)
        {
            var result = await _mediator.Send(new GetActiveProductsByCategoryQuery(categoryId));
            return Ok(new { Success = true, Data = result, Message = "تم جلب منتجات القسم بنجاح." });
        }

        [HttpGet("quick-items")]
        [Authorize(Policy = "VIEW_QUICK_ITEMS")]
        public async Task<IActionResult> GetQuickItems()
        {
            var result = await _mediator.Send(new GetQuickItemsQuery());
            return Ok(new { Success = true, Data = result });
        }

        [HttpGet("low-stock")]
        [Authorize(Policy = "VIEW_LOW_STOCK")]
        public async Task<IActionResult> GetLowStock()
        {
            var result = await _mediator.Send(new GetLowStockProductsQuery());
            return Ok(new { Success = true, Data = result, Message = "تم جلب تقرير النواقص بنجاح." });
        }

       // ================== Product Units (وحدات المنتج) ==================

        [HttpPost("{productId:int}/units")]
        [Authorize(Policy = "CREATE_PRODUCT_UNIT")]
        public async Task<IActionResult> CreateProductUnit(int productId, [FromBody] CreateUnitRequest request)
        {
            var command = new CreateProductUnitCommand(productId, request.UnitName, request.Barcode, request.PiecesPerUnit, request.CurrencyId, request.SalePrice);
            var result = await _mediator.Send(command);

            if (!result.IsSuccess) return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            return StatusCode(result.StatusCode, new { Success = true, Data = result.Data, Message = result.Message });
        }

        [HttpPut("{productId:int}/units/{unitId:int}")]
        [Authorize(Policy = "UPDATE_PRODUCT_UNIT")]
        public async Task<IActionResult> UpdateProductUnit(int productId, int unitId, [FromBody] UpdateUnitRequest request)
        {
            var command = new UpdateProductUnitCommand(unitId, productId, request.UnitName, request.Barcode, request.PiecesPerUnit, request.CurrencyId, request.SalePrice);
            var result = await _mediator.Send(command);

            if (!result.IsSuccess) return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });
        }

        [HttpPut("units/{unitId:int}/deactivate")] // 💡 لا نحتاج ProductId כאن لأن الـ UnitId كافٍ להـ Soft Delete
        [Authorize(Policy = "DEACTIVATE_PRODUCT_UNIT")]
        public async Task<IActionResult> DeactivateProductUnit(int unitId)
        {
            var result = await _mediator.Send(new DeactivateProductUnitCommand(unitId));

            if (!result.IsSuccess) return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });
        }

        [HttpPut("units/{unitId:int}/reactivate")]
        [Authorize(Policy = "REACTIVATE_PRODUCT_UNIT")]
        public async Task<IActionResult> ReactivateProductUnit(int unitId)
        {
            var result = await _mediator.Send(new ReactivateProductUnitCommand(unitId));

            if (!result.IsSuccess) return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            return StatusCode(result.StatusCode, new { Success = true, Message = result.Message });
        }

        [HttpGet("{productId:int}/units")]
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