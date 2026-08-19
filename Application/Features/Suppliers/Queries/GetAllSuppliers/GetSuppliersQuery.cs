using Application.DTOs;
using MediatR;


namespace Application.Features.Suppliers.Queries.GetAllSuppliers
{
    public sealed record GetSuppliersQuery() : IRequest<IReadOnlyList<SupplierListItemDto>>;

}
