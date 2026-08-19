using Application.Common.Models;
using MediatR;


namespace Application.Features.Suppliers.Commands.DeactivateSuppliers
{
    public sealed record DeactivateSupplierCommand(int SupplierId) : IRequest<Result<bool>>;
}
