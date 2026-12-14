using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;
using System.Numerics;


namespace Application.Features.Suppliers.Commands.CreateSuppliers
{
  
    public class CreateSupplierCommandHandler : IRequestHandler<CreateSupplierCommand, Result<int>>
    {
        private readonly ISupplierRepository _SupplierRepo;
        private readonly ICurrentUserService _user;
        private readonly IGenericRepository<Currency> _currencyRepo;
        private readonly IDateTimeProvider _dateTime;


        public CreateSupplierCommandHandler(ISupplierRepository Supplierepo, IGenericRepository<Currency> currencyRepo, ICurrentUserService user, IDateTimeProvider dateTime)
        { 
            _SupplierRepo = Supplierepo;
            _user = user; 
            _currencyRepo = currencyRepo;
            _dateTime = dateTime;
        }

        public async Task<Result<int>> Handle(CreateSupplierCommand request, CancellationToken cancellationToken)
        {
            if(_user.UserId <= 0)
                return Result<int>.Failure("المستخدم غير مصرح له.", 403);

            DateTime now = _dateTime.Now;

            if (!await _currencyRepo.AnyAsync(c => c.CurrencyId == request.DefaultCurrencyId && c.IsActive))
                return Result<int>.Failure("العملة المحدده غير موجودة او معطلة. يرجى اختيار عملة صالحة.", 404);

            var adminId = _user.UserId;
            var supplier = new Supplier
            {
                Name = request.Name.Trim(),
                Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
                DefaultCurrencyId = request.DefaultCurrencyId,
                IsActive = true,
                CreatedAt = now,
                CreatedBy = adminId,
                LastModified = now,
                UserModified = adminId
            };

            await _SupplierRepo.AddAsync(supplier);
            await _SupplierRepo.SaveChangesAsync();

            return Result<int>.Success(supplier.SupplierId,201);
        }


    }
}
