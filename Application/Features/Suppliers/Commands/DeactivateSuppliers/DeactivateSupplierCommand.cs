using Application.DTOs;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Suppliers.Commands.DeactivateSuppliers
{
    public record DeactivateSupplierCommand(int SupplierId) : IRequest<ActionResponse>;
}
