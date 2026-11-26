using Application.Common.Models;
using Application.DTOs.Suppliers;
using MediatR;


namespace Application.Features.Suppliers.Queries.GetAllSuppliers
{
    public sealed record GetSuppliersQuery() : IRequest<Result<IReadOnlyList<SupplierListItemDto>>>;

}
