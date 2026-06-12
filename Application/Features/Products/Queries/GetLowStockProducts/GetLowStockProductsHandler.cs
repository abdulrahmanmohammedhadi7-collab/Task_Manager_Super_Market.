using Application.DTOs;
using Application.Interfaces.Repositories;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Products.Queries.GetLowStockProducts
{
    public class GetLowStockProductsHandler : IRequestHandler<GetLowStockProductsQuery, IReadOnlyList<LowStockProductDto>>
    {
        private readonly IProductRepository _productRepo;
        public GetLowStockProductsHandler(IProductRepository productRepo) => _productRepo = productRepo;

        public async Task<IReadOnlyList<LowStockProductDto>> Handle(GetLowStockProductsQuery request, CancellationToken cancellationToken)
        {
            var products = await _productRepo.GetLowStockProductsAsync();

            return products.Select(p => new LowStockProductDto
            {
                ProductId = p.ProductId,
                Name = p.Name,
                MinStockLevel = p.MinStockLevel,
                CurrentTotalQuantity = p.InventoryBalances.Sum(ib => ib.Quantity)
            }).ToList();
        }
    }
}
