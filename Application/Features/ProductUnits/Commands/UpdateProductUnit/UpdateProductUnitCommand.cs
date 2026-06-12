using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.ProductUnits.Commands.UpdateProductUnit
{
    public record UpdateProductUnitCommand(
        int UnitId,
        int ProductId,
        string UnitName,
        string Barcode,
        decimal PiecesPerUnit,
        int CurrencyId,
        decimal SalePrice
    ) : IRequest<bool>;
}
