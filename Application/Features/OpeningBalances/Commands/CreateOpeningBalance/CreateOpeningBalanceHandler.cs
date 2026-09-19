using Application.Common.Models;
using Application.Interfaces;
using Domain.Entities;
using MediatR;

namespace Application.Features.OpeningBalances.Commands.CreateOpeningBalance
{
    public class CreateOpeningBalanceHandler : IRequestHandler<CreateOpeningBalanceCommand, Result<int>>
    {
        private readonly IOpeningBalanceRepository _openingBalanceRepo;
        private readonly ISupplierRepository _supplierRepo;
        private readonly ICustomerRepository _customerRepo;
        private readonly IGenericRepository<Currency> _currencyRepo;
        private readonly ICurrentUserService _currentUser;

        public CreateOpeningBalanceHandler(IOpeningBalanceRepository openingBalance, ISupplierRepository supplier, ICustomerRepository customer, IGenericRepository<Currency> currency, ICurrentUserService currentUser ) 
        { 
            _openingBalanceRepo = openingBalance;
            _supplierRepo = supplier;
            _customerRepo = customer;
            _currencyRepo = currency;
            _currentUser = currentUser;

        }

        public async Task<Result<int>> Handle(CreateOpeningBalanceCommand request, CancellationToken cancellationToken)
        {
            // 🌟 فحص הوجود (Existence Checks) للـ FKs
            if (request.SupplierId.HasValue && !await _supplierRepo.AnyAsync(s => s.SupplierId == request.SupplierId.Value && s.IsActive))
                return Result<int>.Failure("المورد المحدد غير موجود أو معطل.", 400);

            if (request.CustomerId.HasValue && !await _customerRepo.AnyAsync(c => c.CustomerId == request.CustomerId.Value && c.IsActive))
                return Result<int>.Failure("العميل المحدد غير موجود أو معطل.", 400);

            if (!await _currencyRepo.AnyAsync(c => c.CurrencyId == request.CurrencyId && c.IsActive))
                return Result<int>.Failure("العملة المحددة غير موجودة أو معطلة.", 400);

            // 🌟 الإنشاء
            int adminId = _currentUser.UserId;
            var openingBalance = new OpeningBalance
            {
                SupplierId = request.SupplierId,
                CustomerId = request.CustomerId,
                CurrencyId = request.CurrencyId,
                Amount = request.Amount,
                IsActive = true,

                CreatedAt = DateTime.UtcNow,
                CreatedBy = adminId,
                LastModified = DateTime.UtcNow,
                UserModified = adminId
            };

            await _openingBalanceRepo.AddAsync(openingBalance);
            await _openingBalanceRepo.SaveChangesAsync();

            return Result<int>.Success(openingBalance.BalanceId, 201);
        }
    }
}
