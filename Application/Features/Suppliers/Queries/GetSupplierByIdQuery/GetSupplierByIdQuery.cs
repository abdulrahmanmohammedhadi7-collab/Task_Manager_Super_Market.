using Application.Common.Models;
using Application.DTOs;
using MediatR;


namespace Application.Features.Suppliers.Queries.GetSupplierByIdQuery
{

    public sealed record GetSupplierByIdQuery(int SupplierId) : IRequest<Result<SupplierDetailsDto>>;
}
