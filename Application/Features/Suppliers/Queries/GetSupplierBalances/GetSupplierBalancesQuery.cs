using Application.DTOs;
using MediatR;


namespace Application.Features.Suppliers.Queries.GetSupplierBalances
{
    public sealed record GetSupplierBalancesQuery() : IRequest<IReadOnlyList<SupplierBalanceDto>>;
}
