using Application.DTOs;
using Application.Features.Products.Queries.GetActiveProductsByCategory;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Products.Queries.GetQuickItems
{
    public class GetQuickItemsHandler : IRequestHandler<GetQuickItemsQuery, IReadOnlyList<ProductDto>>
    {
        private readonly IProductRepository _productRepo;
        public GetQuickItemsHandler(IProductRepository productRepo) => _productRepo = productRepo;
        public async Task<IReadOnlyList<ProductDto>> Handle(GetQuickItemsQuery request, CancellationToken cancellationToken)
        {


            var quickProducts = await _productRepo.GetActiveQuickItemsAsync(); 

            return quickProducts.Select(p => new ProductDto
            {
                ProductId = p.ProductId,
                Name = p.Name,
                ImagePath = p.ImagePath,
                IsQuickItem = p.IsQuickItem
            }).ToList();
        }
    } 
}
