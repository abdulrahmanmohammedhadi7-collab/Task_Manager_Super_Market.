using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;

namespace Application.Features.OpeningBalances.Commands.CreateOpeningBalance
{
    public class CreateOpeningBalanceCommandHandler : IRequestHandler<CreateOpeningBalanceCommand, Result<int>>
    {
        private readonly IOpeningBalanceRepository _openingBalanceRepo;
        private readonly ISupplierRepository _supplierRepo;
        private readonly ICustomerRepository _customerRepo;
        private readonly IGenericRepository<Currency> _currencyRepo;
        private readonly ICurrentUserService _currentUser;
        private readonly IDateTimeProvider _dateTime;


        public CreateOpeningBalanceCommandHandler(
            IOpeningBalanceRepository openingBalance, ISupplierRepository supplier,
            ICustomerRepository customer, IGenericRepository<Currency> currency,
            ICurrentUserService currentUser, IDateTimeProvider dateTime ) 
        { 
            _openingBalanceRepo = openingBalance;
            _supplierRepo = supplier;
            _customerRepo = customer;
            _currencyRepo = currency;
            _currentUser = currentUser;
            _dateTime = dateTime;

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

            if (request.CustomerId.HasValue && request.CurrencyId != CurrencyConsts.YER)
                return Result<int>.Failure("أرصدة العملاء الافتتاحية يجب أن تكون بالعملة المحلية (الريال اليمني) فقط.", 400);

            // 🌟 الإنشاء
            int adminId = _currentUser.UserId;
            DateTime now = _dateTime.Now;

            var openingBalance = new OpeningBalance
            {
                SupplierId = request.SupplierId,
                CustomerId = request.CustomerId,
                CurrencyId = request.CurrencyId,
                Amount = request.Amount,
                IsActive = true,

                CreatedAt = now,
                CreatedBy = adminId,
                LastModified = now,
                UserModified = adminId
            };

            await _openingBalanceRepo.AddAsync(openingBalance);
            await _openingBalanceRepo.SaveChangesAsync();

            return Result<int>.Success(openingBalance.BalanceId, 201);
        }
    }
}
