using Application.Common.Models;
using MediatR;

namespace Application.Features.Products.Commands.CreateProducts
{
    public sealed record CreateProductCommand(string Name,int CategoryId,int? SupplierId,int TaxClassId,decimal MinStockLevel,string? ImagePath,bool IsReturnable,bool IsQuickItem) : IRequest<Result<int>>;
}
