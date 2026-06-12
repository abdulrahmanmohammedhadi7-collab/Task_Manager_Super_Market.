using Application.DTOs;
using Application.Interfaces;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.ProductUnits.Queries.GetUnitProductById
{
    public class GetUnitsByProductIdHandler : IRequestHandler<GetUnitsByProductIdQuery, IReadOnlyList<ProductUnitDto>>
    {
        private readonly IProductUnitRepository _repo;

        public GetUnitsByProductIdHandler(IProductUnitRepository repo)
        {
            _repo = repo;
        }

        public async Task<IReadOnlyList<ProductUnitDto>> Handle(GetUnitsByProductIdQuery request, CancellationToken cancellationToken)
        {
            var units = await _repo.GetUnitsByProductIdDtoAsync(request.ProductId);

            return units;
        }
    }

}
