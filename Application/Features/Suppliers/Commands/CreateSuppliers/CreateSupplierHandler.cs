using Application.Common.Models;
using Application.Interfaces;
using Domain.Entities;
using MediatR;
using System.Numerics;


namespace Application.Features.Suppliers.Commands.CreateSuppliers
{
  
    public class CreateSupplierHandler : IRequestHandler<CreateSupplierCommand, Result<int>>
    {
        private readonly ISupplierRepository _SupplierRepo;
        private readonly ICurrentUserService _user;
        private readonly IGenericRepository<Currency> _currencyRepo;


        public CreateSupplierHandler(ISupplierRepository Supplierepo, IGenericRepository<Currency> currencyRepo, ICurrentUserService user)
        { 
            _SupplierRepo = Supplierepo;
            _user = user; 
            _currencyRepo = currencyRepo;
        }

        public async Task<Result<int>> Handle(CreateSupplierCommand request, CancellationToken cancellationToken)
        {
            if(!await _currencyRepo.AnyAsync(c => c.CurrencyId == request.DefaultCurrencyId && c.IsActive))
                return Result<int>.Failure("العملة المحدده غير موجودة او معطلة. يرجى اختيار عملة صالحة.", 404);

            var adminId = _user.UserId;
            var supplier = new Supplier
            {
                Name = request.Name.Trim(),
                Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
                DefaultCurrencyId = request.DefaultCurrencyId,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = adminId,
                LastModified = DateTime.UtcNow,
                UserModified = adminId
            };

            await _SupplierRepo.AddAsync(supplier);
            await _SupplierRepo.SaveChangesAsync();

            return Result<int>.Success(supplier.SupplierId,201);
        }


    }
}
