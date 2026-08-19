using Application.Common.Models;
using MediatR;


namespace Application.Features.Suppliers.Commands.ReactivateSuppliers
{
    public sealed record ReactivateSupplierCommand(int SupplierId) : IRequest<Result<bool>>;
}
