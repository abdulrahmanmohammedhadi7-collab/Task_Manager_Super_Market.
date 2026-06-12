using Application.DTOs;
using Application.Interfaces.Repositories;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Products.Queries.GetActiveProductsByCategory
{
    public class GetActiveProductsByCategoryHandler : IRequestHandler<GetActiveProductsByCategoryQuery, IReadOnlyList<ProductDto>>
    {
        private readonly IProductRepository _productRepo;
        public GetActiveProductsByCategoryHandler(IProductRepository productRepo) => _productRepo = productRepo;

        public async Task<IReadOnlyList<ProductDto>> Handle(GetActiveProductsByCategoryQuery request, CancellationToken cancellationToken)
        {
            var products = await _productRepo.GetActiveProductsByCategoryIdAsync(request.CategoryId);

            return products.Select(p => new ProductDto
            {
                ProductId = p.ProductId,
                Name = p.Name,
                ImagePath = p.ImagePath,
                IsQuickItem = p.IsQuickItem
            }).ToList();
        }
    }
}
