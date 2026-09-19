using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using MediatR;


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
            return await _repository.GetAllAsync(s => new SupplierListItemDto
            {
                SupplierId = s.SupplierId,
                DefaultCurrencyId = s.DefaultCurrencyId,
                Name = s.Name,
                Phone = s.Phone,
                IsActive = s.IsActive
            });
        }
    }
}
