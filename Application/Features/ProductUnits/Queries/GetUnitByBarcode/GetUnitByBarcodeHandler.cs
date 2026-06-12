using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Domain.Entities;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.ProductUnits.Queries.GetUnitByBarcode
{
    public class GetUnitByBarcodeHandler : IRequestHandler<GetUnitByBarcodeQuery, ProductUnitDto>
    {
        private readonly IProductUnitRepository _repo;

        public GetUnitByBarcodeHandler(IProductUnitRepository repo)
        {
            _repo = repo;
        }

        public async Task<ProductUnitDto> Handle(GetUnitByBarcodeQuery request, CancellationToken cancellationToken)
        {
            var unit = await _repo.GetUnitByBarcodeDtoAsync(request.Barcode);

            if (unit == null)
            {
                throw new NotFoundException(nameof(ProductUnit), request.Barcode);
            }

            return unit;
        }
    }
}
