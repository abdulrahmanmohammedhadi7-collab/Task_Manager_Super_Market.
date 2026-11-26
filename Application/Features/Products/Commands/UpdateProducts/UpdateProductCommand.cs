using Application.Common.Models;
using MediatR;


namespace Application.Features.Products.Commands.UpdateProducts
{
    public sealed record UpdateProductCommand(
        int ProductId,
        string Name,
        int CategoryId,
        int? SupplierId,
        int TaxClassId,
        decimal MinStockLevel,
        string? ImagePath,
        bool IsReturnable,
        bool IsQuickItem
    ) : IRequest<Result<bool>>;
}
