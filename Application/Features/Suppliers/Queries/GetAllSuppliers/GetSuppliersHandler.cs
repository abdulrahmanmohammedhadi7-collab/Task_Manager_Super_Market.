using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Suppliers.Queries.GetAllSuppliers
{
    public class GetSuppliersHandler : IRequestHandler<GetSuppliersQuery, IReadOnlyList<SupplierListItemDto>>
    {
        private readonly IGenericRepository<Supplier> _repository;

        public GetSuppliersHandler(IGenericRepository<Supplier> repository)
        {
            _repository = repository;
        }

        public async Task<IReadOnlyList<SupplierListItemDto>> Handle(GetSuppliersQuery request, CancellationToken cancellationToken)
        {
            var suppliers = await _repository.GetAllAsync();

            return suppliers.Select(s => new SupplierListItemDto
            {
                SupplierId = s.SupplierId,
                Name = s.Name,
                Phone = s.Phone,
                IsActive = s.IsActive
            }).ToList();
        }
    }
}
