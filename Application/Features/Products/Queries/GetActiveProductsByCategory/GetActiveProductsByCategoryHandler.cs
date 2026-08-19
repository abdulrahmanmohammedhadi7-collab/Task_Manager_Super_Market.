using Application.DTOs;
using Application.Interfaces.Repositories;
using MediatR;


namespace Application.Features.Products.Queries.GetActiveProductsByCategory
{
    public class GetActiveProductsByCategoryHandler : IRequestHandler<GetActiveProductsByCategoryQuery, IReadOnlyList<ProductDto>>
    {
        private readonly IProductRepository _productRepo;
        public GetActiveProductsByCategoryHandler(IProductRepository productRepo) => _productRepo = productRepo;

        public async Task<IReadOnlyList<ProductDto>> Handle(GetActiveProductsByCategoryQuery request, CancellationToken cancellationToken)
        {
           return await _productRepo.GetAllAsync(

               selector: p => new ProductDto
               {
                   ProductId = p.ProductId,
                   Name = p.Name,
                   ImagePath = p.ImagePath,
                   IsQuickItem = p.IsQuickItem
               },
               predicate: u => u.CategoryId == request.CategoryId && u.IsActive == true
               );

          
        }
    }
}
