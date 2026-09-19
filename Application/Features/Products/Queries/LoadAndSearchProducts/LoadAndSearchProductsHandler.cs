using Application.DTOs;
using Application.Interfaces.Models;
using Application.Interfaces.Repositories;
using MediatR;


namespace Application.Features.Products.Queries.SearchProductsAdmin
{
    public class LoadAndSearchProductsHandler : IRequestHandler<LoadAndSearchProductsQuery, PagedResult<ProductDetailsDto>>
    {
        private readonly IProductRepository _productRepo;
        public LoadAndSearchProductsHandler(IProductRepository productRepo) => _productRepo = productRepo;

        public async Task<PagedResult<ProductDetailsDto>> Handle(LoadAndSearchProductsQuery request, CancellationToken cancellationToken)
        {
            // جلب البيانات المقصوصة من الداتابيز
            var result = await _productRepo.LoadAndSearchProductsAsync(
          request.SearchTerm, request.CategoryId, request.SupplierId, request.IsActive, request.PageNumber, request.PageSize);

            return new PagedResult<ProductDetailsDto>
            {
                Items = result.Items,
                TotalCount = result.TotalCount,
                PageNumber = request.PageNumber,
                PageSize = request.PageSize
            };
        }
    }
}
