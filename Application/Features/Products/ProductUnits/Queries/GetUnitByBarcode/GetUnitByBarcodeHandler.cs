using Application.Common.Models;
using Application.DTOs;
using Application.Interfaces.Persistence;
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
            if (string.IsNullOrWhiteSpace(request.Barcode))
                return Result<ProductUnitDto>.Failure("الباركود مطلوب.", 400);

            string cleanBarcode = request.Barcode.Trim();

            var unitDto = await _repo.GetAsync(
                    predicate: u => u.Barcode == cleanBarcode && u.IsActive && u.Product.IsActive,
                    selector: u => new ProductUnitDto
                    (
                        u.UnitId,
                        u.ProductId,
                        u.Product.Name,
                        u.UnitName,
                        u.Barcode,
                        u.PiecesPerUnit,
                        u.Currency.Symbol,
                        u.SalePrice

                    ));


            if (unitDto == null)
                return Result<ProductUnitDto>.Failure("وحدة المنتج التابعه لهذا الباركود غير موجودة", 404);
            

            return Result<ProductUnitDto>.Success(unitDto);
        }
    }
}
