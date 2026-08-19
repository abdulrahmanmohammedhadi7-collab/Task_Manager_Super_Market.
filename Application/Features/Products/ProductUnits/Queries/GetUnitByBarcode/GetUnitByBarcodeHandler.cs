using Application.Common.Models;
using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using MediatR;


namespace Application.Features.Products.ProductUnits.Queries.GetUnitByBarcode
{
    public class GetUnitByBarcodeHandler : IRequestHandler<GetUnitByBarcodeQuery, Result<ProductUnitDto>>
    {
        private readonly IGenericRepository<ProductUnit> _repo;

        public GetUnitByBarcodeHandler(IGenericRepository<ProductUnit> repo)
        {
            _repo = repo;
        }

        public async Task<Result<ProductUnitDto>> Handle(GetUnitByBarcodeQuery request, CancellationToken cancellationToken)
        {
            var unitDto = await _repo.GetAsync(
                    predicate: u => u.Barcode == request.Barcode && u.IsActive == true,
                    selector: u => new ProductUnitDto
                    {
                        UnitId = u.UnitId,
                        ProductId = u.ProductId,
                        ProductName = u.Product.Name,
                        UnitName = u.UnitName,
                        Barcode = u.Barcode,
                        PiecesPerUnit = u.PiecesPerUnit,
                        CurrencySymbol = u.Currency.Symbol,
                        SalePrice = u.SalePrice

                    });


            if (unitDto == null)
                return Result<ProductUnitDto>.Failure("وحدة المنتج التابعه لهذا الباركود غير موجودة", 404);
            

            return Result<ProductUnitDto>.Success(unitDto);
        }
    }
}
