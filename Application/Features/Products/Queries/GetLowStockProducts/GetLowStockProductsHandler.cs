using Application.DTOs;
using Application.Interfaces.Repositories;
using MediatR;


namespace Application.Features.Products.Queries.GetLowStockProducts
{
    public class GetLowStockProductsHandler : IRequestHandler<GetLowStockProductsQuery, IReadOnlyList<LowStockProductDto>>
    {
        private readonly IProductRepository _productRepo;
        public GetLowStockProductsHandler(IProductRepository productRepo) => _productRepo = productRepo;

        public async Task<IReadOnlyList<LowStockProductDto>> Handle(GetLowStockProductsQuery request, CancellationToken cancellationToken)
        {
            return await _productRepo.GetLowStockProductsAsync();
        }
    }
}
