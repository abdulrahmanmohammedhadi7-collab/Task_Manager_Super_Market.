using Application.Common.Models;
using Application.DTOs;
using MediatR;

namespace Application.Features.Products.ProductUnits.Queries.GetUnitByBarcode
{
    public sealed record GetUnitByBarcodeQuery(string Barcode) : IRequest<Result<ProductUnitDto>>;
}
