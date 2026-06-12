using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Products.Commands.CreateProducts
{

    public record CreateProductCommand(
        string Name,
        int CategoryId,
        int? SupplierId,
        int TaxClassId,
        decimal MinStockLevel,
        string? ImagePath,
        bool IsReturnable,
        bool IsQuickItem
    ) : IRequest<int>;
}
