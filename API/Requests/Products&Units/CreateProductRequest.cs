using Application.Features.Products.Commands.CreateProducts;

namespace API.Requests.Products
{
    public record CreateProductRequest(
      string Name,
      int CategoryId,
      int? SupplierId,
      int TaxClassId,
      decimal MinStockLevel,
      string? ImagePath,
      bool IsReturnable,
      bool IsQuickItem,
      IReadOnlyList<CreateProductInitialUnitDto> Units
  );
}


