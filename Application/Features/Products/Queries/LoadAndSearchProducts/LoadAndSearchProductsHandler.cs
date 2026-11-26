using Application.Common.Models;
using Application.DTOs;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.Products.Queries.SearchProductsAdmin
{
    public sealed class LoadAndSearchProductsHandler: IRequestHandler<LoadAndSearchProductsQuery, Result<PagedResult<ProductDetailsDto>>>
    {
        private readonly IProductRepository _productRepo;

        public LoadAndSearchProductsHandler(IProductRepository productRepo)
        {
            _productRepo = productRepo;
        }

        public async Task<Result<PagedResult<ProductDetailsDto>>> Handle(LoadAndSearchProductsQuery request,CancellationToken cancellationToken)
        {
            var result = await _productRepo.LoadAndSearchProductsAsync(
                request.SearchTerm,
                request.CategoryId,
                request.SupplierId,
                request.IsActive,
                request.PageNumber,
                request.PageSize
            );

            return Result<PagedResult<ProductDetailsDto>>.Success(result,200);
        }
    }
}
