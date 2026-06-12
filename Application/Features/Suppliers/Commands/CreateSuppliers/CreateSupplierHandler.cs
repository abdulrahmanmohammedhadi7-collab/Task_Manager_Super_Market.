using Application.Interfaces;
using Domain.Entities;
using MediatR;


namespace Application.Features.Suppliers.Commands.CreateSuppliers
{
  
    public class CreateSupplierHandler : IRequestHandler<CreateSupplierCommand, int>
    {
        private readonly ISupplierRepository _SupplierRepo;
        private readonly ICurrentUserService _user; 

        public CreateSupplierHandler(ISupplierRepository Supplierepo, ICurrentUserService user)
        { _SupplierRepo = Supplierepo; _user = user; }

        public async Task<int> Handle(CreateSupplierCommand request, CancellationToken cancellationToken)
        {
            var adminId = _user.UserId;
            var supplier = new Supplier
            {
                Name = request.Name.Trim(),
                Phone = request.Phone?.Trim(),
                Notes = request.Notes?.Trim(),
                OpeningBalanceYer = 0,
                OpeningBalanceSar = 0,
                CurrentBalanceYer = 0,
                CurrentBalanceSar = 0,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = adminId,
                LastModified = DateTime.UtcNow,
                UserModified = adminId
            };

            await _SupplierRepo.AddAsync(supplier);
            await _SupplierRepo.SaveChangesAsync(); 
            return supplier.SupplierId;
        }


    }
}
