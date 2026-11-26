using Application.Common.Models;
using Application.DTOs;
using Application.Interfaces.Models;
using MediatR;

namespace Application.Features.Products.Queries.SearchProductsAdmin
{
    public sealed record LoadAndSearchProductsQuery(
        string? SearchTerm,
         int? CategoryId,
        int? SupplierId,
        bool? IsActive,
        int PageNumber = 1,  // 👈 الصفحة الأولى افتراضياً
        int PageSize = 20    // 👈 20 منتجاً افتراضياً
    ) : IRequest<Result<PagedResult<ProductDetailsDto>>>; 

}
