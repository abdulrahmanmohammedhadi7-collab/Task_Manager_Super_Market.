using Application.Common.Models;
using MediatR;


namespace Application.Features.Products.ProductUnits.Commands.CreateProductUnit;

public sealed record CreateProductUnitCommand(
    int ProductId,
    string UnitName,
    string Barcode,
    decimal PiecesPerUnit,
    int CurrencyId,
    decimal SalePrice,
    decimal InitialCostYER = 0m
) : IRequest<Result<int>>;

