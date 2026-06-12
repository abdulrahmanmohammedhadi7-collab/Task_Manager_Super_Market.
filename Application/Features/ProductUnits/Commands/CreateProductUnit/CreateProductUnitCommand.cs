using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.ProductUnits.Commands.CreateProductUnit;
 public record CreateProductUnitCommand(
        int ProductId,
        string UnitName,
        string Barcode,
        decimal PiecesPerUnit,
        int CurrencyId,
        decimal SalePrice
    ) : IRequest<int>;

