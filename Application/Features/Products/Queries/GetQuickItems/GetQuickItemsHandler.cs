using Application.DTOs;
using Application.Interfaces.Repositories;
using MediatR;

namespace Application.Features.Products.Queries.GetQuickItems
{
    public class GetQuickItemsHandler : IRequestHandler<GetQuickItemsQuery, IReadOnlyList<ProductDto>>
    {
        private readonly IProductRepository _productRepo;
        public GetQuickItemsHandler(IProductRepository productRepo) => _productRepo = productRepo;
        public async Task<IReadOnlyList<ProductDto>> Handle(GetQuickItemsQuery request, CancellationToken cancellationToken)
        {
           return await _productRepo.GetAllAsync(
               
               selector: p => new ProductDto
               {
                   ProductId = p.ProductId,
                   Name = p.Name,
                   ImagePath = p.ImagePath,
                   IsQuickItem = p.IsQuickItem
               },

               predicate: u => u.IsActive == true && u.IsQuickItem == true
               );    
        }
    } 
}
