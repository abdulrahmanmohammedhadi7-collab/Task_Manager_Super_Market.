using Application.Common.Models;
using Application.DTOs;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.Products.Queries.GetLowStockProducts
{
    public sealed class GetLowStockProductsHandler
      : IRequestHandler<GetLowStockProductsQuery, Result<IReadOnlyList<LowStockProductDto>>>
    {
        private readonly IProductRepository _productRepo;

        public GetLowStockProductsHandler(IProductRepository productRepo)
        {
            _productRepo = productRepo;
        }

        public async Task<Result<IReadOnlyList<LowStockProductDto>>> Handle(
            GetLowStockProductsQuery request,
            CancellationToken cancellationToken)
        {
            var products = await _productRepo.GetLowStockProductsAsync();

            return Result<IReadOnlyList<LowStockProductDto>>.Success(
                products,
                200,
                "تم جلب المنتجات منخفضة المخزون بنجاح."
            );
        }
    }
}
