using Application.DTOs;
using MediatR;


namespace Application.Features.Suppliers.Queries.GetSupplierByIdQuery
{

    public record GetSupplierByIdQuery(int SupplierId) : IRequest<SupplierDetailsDto>;
}
