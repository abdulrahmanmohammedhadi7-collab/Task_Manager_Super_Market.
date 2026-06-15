
using API._ٌRequests;
using Application.Features.Products.Commands.CreateProducts;
using Application.Features.Products.Commands.DeactivateProducts;
using Application.Features.Products.Commands.ReactiveateProducts;
using Application.Features.Products.Commands.UpdateProducts;
using Application.Features.Products.Queries.GetActiveProductsByCategory;
using Application.Features.Products.Queries.GetLowStockProducts;
using Application.Features.Products.Queries.GetQuickItems;
using Application.Features.Products.Queries.SearchProductsAdmin;
using Application.Features.ProductUnits.Queries.GetUnitByBarcode;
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

     
        [HttpPost]
        [Authorize(Policy = "CREATE_PRODUCT")]
        public async Task<IActionResult> CreateProduct([FromBody] CreateProductRequest request)
        {
            var command = new CreateProductCommand(
                request.Name, request.CategoryId, request.SupplierId,
                request.TaxClassId, request.MinStockLevel, request.ImagePath,
                request.IsReturnable, request.IsQuickItem
            );

            var result = await _mediator.Send(command);

            return Ok(new { Success = true, Data = result, Message = "تم إنشاء المنتج بنجاح." });
        }


        [HttpPut("{id}")] 
        [Authorize(Policy = "UPDATE_PRODUCT")]
        public async Task<IActionResult> UpdateProduct(int id, [FromBody] UpdateProductRequest request)
        {
            var command = new UpdateProductCommand(
                id, request.Name, request.CategoryId, request.SupplierId,
                request.TaxClassId, request.MinStockLevel, request.ImagePath,
                request.IsReturnable, request.IsQuickItem
            );

            var result = await _mediator.Send(command);

            return Ok(new { Success = true, Data = result, Message = "تم تعديل المنتج بنجاح." });
        }


        [HttpPut("{id}/deactivate")] 
        [Authorize(Policy = "DEACTIVATE_PRODUCT")]
        public async Task<IActionResult> DeactivateProduct(int id)
        {
            var command = new DeactivateProductCommand(id);
            var result = await _mediator.Send(command);

            return Ok(new { result.Success, result.Message });
        }


        [HttpPut("{id}/reactivate")]
        [Authorize(Policy = "REACTIVATE_PRODUCT")]
        public async Task<IActionResult> ReactivateProduct(int id)
        {
            var command = new ReactivateProductCommand(id);
            var result = await _mediator.Send(command);

            return Ok(new { result.Success, Data = result,result.Message });
        }

        [HttpGet("category/{categoryId}/active")]
       [Authorize(Policy = "VIEW_ACTIVE_PRODUCT_BY_CATEGORY")] 
        public async Task<IActionResult> GetActiveProductByCategory(int categoryId)
        {
            var result = await _mediator.Send(new GetActiveProductsByCategoryQuery(categoryId));
            return Ok(new { Success = true, Data = result, Message = "تم جلب منتجات القسم بنجاح." });
        }

        [Authorize(Policy = "VIEW_QUICK_ITEMS")]
        [HttpGet("quick-items")] // مسار مخصص للأزرار السريعة
        public async Task<IActionResult> GetQuickItems()
        {
            var query = new GetQuickItemsQuery();
            var products = await _mediator.Send(query);
            return Ok(new { Success = true, Data = products });
        }

        [HttpGet("search")]
        [Authorize(Policy = "MANAGE_PRODUCTS_SEARCH")]
        // 👈 نضع הכلاس هنا مباشرة
        public async Task<IActionResult> SearchAdmin([FromQuery] SearchProductsRequest request)
        {
            var query = new SearchProductsAdminQuery(
                request.SearchTerm,
                request.SupplierId,
                request.IsActive,
                request.PageNumber,
                request.PageSize
            );

            var result = await _mediator.Send(query);

            return Ok(new { Success = true, Data = result, Message = "تم البحث بنجاح." });
        }

        [HttpGet("low-stock")]
        [Authorize(Policy = "VIEW_LOW_STOCK")] 
        public async Task<IActionResult> GetLowStock()
        {
            var result = await _mediator.Send(new GetLowStockProductsQuery());
            return Ok(new { Success = true, Data = result, Message = "تم جلب تقرير النواقص بنجاح." });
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