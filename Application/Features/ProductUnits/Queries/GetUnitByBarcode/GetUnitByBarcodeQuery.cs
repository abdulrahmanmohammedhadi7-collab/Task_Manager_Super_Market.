using Application.DTOs;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.ProductUnits.Queries.GetUnitByBarcode
{
    public record GetUnitByBarcodeQuery(string Barcode) : IRequest<ProductUnitDto>;
}
