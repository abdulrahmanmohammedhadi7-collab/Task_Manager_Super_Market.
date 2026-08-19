using Application.DTOs;
using Application.Interfaces.Models;
using Application.Interfaces.Repositories;
using MediatR;


namespace Application.Features.Products.Queries.SearchProductsAdmin
{
    public class SearchProductsAdminHandler : IRequestHandler<SearchProductsAdminQuery, PagedResult<ProductAdminDto>>
    {
        private readonly IProductRepository _productRepo;
        public SearchProductsAdminHandler(IProductRepository productRepo) => _productRepo = productRepo;

        public async Task<PagedResult<ProductAdminDto>> Handle(SearchProductsAdminQuery request, CancellationToken cancellationToken)
        {
            // جلب البيانات المقصوصة من الداتابيز
            var result = await _productRepo.SearchProductsPagedAsync(
          request.SearchTerm, request.SupplierId, request.IsActive, request.PageNumber, request.PageSize);

            return new PagedResult<ProductAdminDto>
            {
                Items = result.Items,
                TotalCount = result.TotalCount,
                PageNumber = request.PageNumber,
                PageSize = request.PageSize
            };
        }
    }
}
