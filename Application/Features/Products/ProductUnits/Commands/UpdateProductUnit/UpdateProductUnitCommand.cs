using Application.Common.Models;
using MediatR;


namespace Application.Features.Products.ProductUnits.Commands.UpdateProductUnit
{
    public sealed record UpdateProductUnitCommand(int UnitId,int ProductId,string UnitName,string Barcode,decimal PiecesPerUnit,int CurrencyId,decimal SalePrice) : IRequest<Result<bool>>;
}
