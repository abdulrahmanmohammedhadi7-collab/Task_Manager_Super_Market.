using Application.Common.Models;
using Application.DTOs;
using Application.Interfaces;
using MediatR;


namespace Application.Features.Suppliers.Queries.GetSupplierByIdQuery
{
    public class GetSupplierByIdHandler : IRequestHandler<GetSupplierByIdQuery, Result<SupplierDetailsDto>>
    {
        private readonly ISupplierRepository _SupplierRepo;

        public GetSupplierByIdHandler(ISupplierRepository repo)
        {
            _SupplierRepo = repo;
        }

        public async Task<Result<SupplierDetailsDto>> Handle(GetSupplierByIdQuery request, CancellationToken cancellationToken)
        {
            var supplierDetails = await _SupplierRepo.GetSupplierDetailsAsync(request.SupplierId);

            if (supplierDetails == null)
                return Result<SupplierDetailsDto>.Failure("المورد غير موجود.", 404);

            return Result<SupplierDetailsDto>.Success(supplierDetails);
        }
    }
}
