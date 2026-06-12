using MediatR;


namespace Application.Features.Products.Commands.UpdateProducts
{
    public record UpdateProductCommand(
         int ProductId, 
         string Name,
         int CategoryId,
         int? SupplierId,
         int TaxClassId,
         decimal MinStockLevel,
         string? ImagePath,
         bool IsReturnable,
         bool IsQuickItem
     ) : IRequest<bool>;
}
