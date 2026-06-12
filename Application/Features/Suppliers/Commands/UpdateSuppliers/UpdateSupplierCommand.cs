using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Suppliers.Commands.UpdateSuppliers
{
    public record UpdateSupplierCommand(
         int SupplierId,
         string Name,
         string? Phone,
         string? Notes) : IRequest<bool>;
}
