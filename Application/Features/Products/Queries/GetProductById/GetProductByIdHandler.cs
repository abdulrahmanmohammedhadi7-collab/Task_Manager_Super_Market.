using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces.Repositories;
using Domain.Entities;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Products.Queries.GetProductById
{
    public class GetProductByIdHandler : IRequestHandler<GetProductByIdQuery, ProductDetailsDto>
    {
        private readonly IProductRepository _productRepo;

        public GetProductByIdHandler(IProductRepository productRepo)
        {
            _productRepo = productRepo;
        }

        public async Task<ProductDetailsDto> Handle(GetProductByIdQuery request, CancellationToken cancellationToken)
        {

            var productDto = await _productRepo.GetProductDetailsDtoAsync(request.ProductId);

            if (productDto == null)
                throw new NotFoundException(nameof(Product), request.ProductId);

            return productDto;
        }
    }
}
