using Application.Common.Models;
using Application.DTOs;
using Application.Interfaces;
using MediatR;


namespace Application.Features.Suppliers.Queries.GetSupplierByIdQuery
{
    public class GetSupplierByIdHandler : IRequestHandler<GetSupplierByIdQuery, Result<SupplierDetailsDto>>
    {
        private readonly ISupplierRepository _repo;

        public GetSupplierByIdHandler(ISupplierRepository repo)
        {
            _repo = repo;
        }

        public async Task<Result<SupplierDetailsDto>> Handle(GetSupplierByIdQuery request, CancellationToken cancellationToken)
        {
            var supplier = await _repo.GetAsync(

             predicate: s => s.SupplierId == request.SupplierId,
             selector: u => new SupplierDetailsDto
             {
                 SupplierId = u.SupplierId,
                 Name = u.Name,
                 Phone = u.Phone,
                 Notes = u.Notes,
                 IsActive = u.IsActive,
                 CurrentBalanceYER = u.CurrentBalanceYer,
                 CurrentBalanceSAR = u.CurrentBalanceSar,
                 OpeningBalanceYER = u.OpeningBalanceYer,
                 OpeningBalanceSAR = u.OpeningBalanceSar,
                 CreatedAt = u.CreatedAt,
                 CreatedBy = u.CreatedBy,
                 LastModified = u.LastModified,
                 UserModified = u.UserModified,
                 DeactivatedByUserId = u.DeactivatedByUserId,
                 DeactivatedDate = u.DeactivatedDate,

             });

            if (supplier == null)
                return Result<SupplierDetailsDto>.Failure("لا يمكن جلب بيانات المورد لانه غير موجود",404);

            return Result<SupplierDetailsDto>.Success(supplier);
        }
    }
}
