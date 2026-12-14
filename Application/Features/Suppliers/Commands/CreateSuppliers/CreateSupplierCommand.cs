using Application.Common.Models;
using MediatR;

namespace Application.Features.Suppliers.Commands.CreateSuppliers
{
    public sealed record CreateSupplierCommand(
        string Name, string? Phone, string? Notes,
        int DefaultCurrencyId) : IRequest<Result<int>>;
}
