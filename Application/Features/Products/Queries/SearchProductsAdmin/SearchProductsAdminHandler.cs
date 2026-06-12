using Application.DTOs;
using Application.Interfaces.Models;
using Application.Interfaces.Repositories;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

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

            var dtos = result.Items.Select(p => new ProductAdminDto
            {
                ProductId = p.ProductId,
                Name = p.Name,
                CategoryName = p.Category?.Name ?? "غير محدد",
                SupplierName = p.Supplier?.Name,
                IsActive = p.IsActive
            }).ToList();

            return new PagedResult<ProductAdminDto>
            {
                Items = dtos,
                TotalCount = result.TotalCount,
                PageNumber = request.PageNumber,
                PageSize = request.PageSize
            };
        }
    }
}
