using Application.Common.Models;
using MediatR;


namespace Application.Features.Suppliers.Commands.UpdateSuppliers
{
    public sealed record UpdateSupplierCommand(
        int SupplierId,string Name,string? Phone
        ,string? Notes, int DefaultCurrencyId) : IRequest<Result<bool>>;
}
