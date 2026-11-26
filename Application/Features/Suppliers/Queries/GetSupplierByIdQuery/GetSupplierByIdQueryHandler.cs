using Application.Common.Models;
using Application.DTOs.Suppliers;
using Application.Interfaces.Persistence;
using MediatR;


namespace Application.Features.Suppliers.Queries.GetSupplierByIdQuery
{
    public class GetSupplierByIdQueryHandler : IRequestHandler<GetSupplierByIdQuery, Result<SupplierDetailsDto>>
    {
        private readonly ISupplierRepository _SupplierRepo;

        public GetSupplierByIdQueryHandler(ISupplierRepository repo)
        {
            _SupplierRepo = repo;
        }

        public async Task<Result<SupplierDetailsDto>> Handle(GetSupplierByIdQuery request, CancellationToken cancellationToken)
        {
            if (request.SupplierId <= 0)
                return Result<SupplierDetailsDto>.Failure("رقم المورد غير صالح.", 400);

            var supplierDetails = await _SupplierRepo.GetSupplierDetailsAsync(request.SupplierId);

            if (supplierDetails == null)
                return Result<SupplierDetailsDto>.Failure("المورد غير موجود.", 404);

            return Result<SupplierDetailsDto>.Success(supplierDetails);
        }
    }
}
