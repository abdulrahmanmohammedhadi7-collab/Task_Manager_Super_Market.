using Application.Common.Models;
using Application.DTOs.Suppliers;
using MediatR;


namespace Application.Features.Suppliers.Queries.GetSupplierByIdQuery
{

    public sealed record GetSupplierByIdQuery(int SupplierId) : IRequest<Result<SupplierDetailsDto>>;
}
