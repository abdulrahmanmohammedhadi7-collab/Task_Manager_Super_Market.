using Application.DTOs;
using Application.Exceptions;
using Application.Interfaces;
using Domain.Entities;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Suppliers.Queries.GetSupplierByIdQuery
{
    public class GetSupplierByIdHandler : IRequestHandler<GetSupplierByIdQuery, SupplierDetailsDto>
    {
        private readonly ISupplierRepository _repo;

        public GetSupplierByIdHandler(ISupplierRepository repo)
        {
            _repo = repo;
        }

        public async Task<SupplierDetailsDto> Handle(GetSupplierByIdQuery request, CancellationToken cancellationToken)
        {
            var supplier = await _repo.GetAsync(s => s.SupplierId == request.SupplierId);

            if (supplier == null)
                throw new NotFoundException(nameof(Supplier), request.SupplierId);

            return new SupplierDetailsDto
            {
                SupplierId = supplier.SupplierId,
                Name = supplier.Name,
                Phone = supplier.Phone,
                Notes = supplier.Notes,
                IsActive = supplier.IsActive,
                CurrentBalanceYER = supplier.CurrentBalanceYer,
                CurrentBalanceSAR = supplier.CurrentBalanceSar,
                OpeningBalanceYER = supplier.OpeningBalanceYer,
                OpeningBalanceSAR = supplier.OpeningBalanceSar,
                CreatedAt = supplier.CreatedAt,
                CreatedBy = supplier.CreatedBy,
                LastModified = supplier.LastModified,
                UserModified = supplier.UserModified,
                DeactivatedByUserId = supplier.DeactivatedByUserId,
                DeactivatedDate = supplier.DeactivatedDate,
            };
        }
    }
}
