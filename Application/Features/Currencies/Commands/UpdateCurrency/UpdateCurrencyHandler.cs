using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using MediatR;


namespace Application.Features.Currencies.Commands.UpdateCurrency
{


    public class UpdateCurrencyHandler : IRequestHandler<UpdateCurrencyCommand, Result<bool>>
    {
        private readonly IGenericRepository<Currency> _currencyRepo;
        private readonly IExchangeRateRepository _exchangeRateRepo;
        private readonly ISupplierRepository _supplierRepo;
        private readonly ICustomerRepository _customerRepo;
        private readonly IOpeningBalanceRepository _openingBalanceRepo;
        private readonly IFinancialAccountRepository _accountRepo;
        private readonly IGenericRepository<ProductUnit> _unitRepo;
        private readonly IGenericRepository<OrderDetail> _orderDetailRepo;
        private readonly IGenericRepository<CashTransaction> _cashRepo;
        private readonly IGenericRepository<PurchaseInvoice> _purchaseRepo;
        private readonly IGenericRepository<PurchaseReturn> _purchaseReturnRepo;
        private readonly ICurrentUserService _currentUser;
        private readonly IDateTimeProvider _dateTime;

        public UpdateCurrencyHandler(
            IGenericRepository<Currency> currencyRepo,
            IExchangeRateRepository exchangeRateRepo,
            ISupplierRepository supplierRepo,
            ICustomerRepository customerRepo,
            IOpeningBalanceRepository openingBalanceRepo,
            IFinancialAccountRepository accountRepo,
            IGenericRepository<ProductUnit> unitRepo,
            IGenericRepository<OrderDetail> orderDetailRepo,
            IGenericRepository<CashTransaction> cashRepo,
            IGenericRepository<PurchaseInvoice> purchaseRepo,
            IGenericRepository<PurchaseReturn> purchaseReturnRepo,
            ICurrentUserService currentUser,
            IDateTimeProvider dateTime)
        {
            _currencyRepo = currencyRepo;
            _exchangeRateRepo = exchangeRateRepo;
            _supplierRepo = supplierRepo;
            _customerRepo = customerRepo;
            _openingBalanceRepo = openingBalanceRepo;
            _accountRepo = accountRepo;
            _unitRepo = unitRepo;
            _orderDetailRepo = orderDetailRepo;
            _cashRepo = cashRepo;
            _purchaseRepo = purchaseRepo;
            _purchaseReturnRepo = purchaseReturnRepo;
            _currentUser = currentUser;
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> Handle(UpdateCurrencyCommand request, CancellationToken cancellationToken)
        {
            int adminId = _currentUser.UserId;
            if (adminId <= 0)
                return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

            var currency = await _currencyRepo.GetTrackedAsync(c => c.CurrencyId == request.CurrencyId);
            if (currency == null)
                return Result<bool>.Failure("العملة المطلوبة غير موجودة.", 404);

            string normalizedCode = request.CurrencyCode.Trim().ToUpperInvariant();
            string normalizedName = request.CurrencyName.Trim();
            string? normalizedSymbol = string.IsNullOrWhiteSpace(request.Symbol) ? null : request.Symbol.Trim();

            // حماية رمز العملة الأساسية أو أي عملة ارتبطت بأي جدول من الـ 10 جداول المرجعية/الحركية
            bool isCodeChanged = !string.Equals(currency.CurrencyCode, normalizedCode, StringComparison.OrdinalIgnoreCase);
            if (isCodeChanged)
            {
                if (currency.IsBase)
                    return Result<bool>.Failure("لا يمكن تغيير رمز العملة الأساسية للنظام.", 409);

                bool hasHistory =
                    await _exchangeRateRepo.AnyAsync(e => e.CurrencyId == currency.CurrencyId) ||
                    await _supplierRepo.AnyAsync(s => s.DefaultCurrencyId == currency.CurrencyId) ||
                    await _customerRepo.AnyAsync(c => c.DefaultCurrencyId == currency.CurrencyId) ||
                    await _openingBalanceRepo.AnyAsync(ob => ob.CurrencyId == currency.CurrencyId) ||
                    await _accountRepo.AnyAsync(a => a.BaseCurrencyId == currency.CurrencyId) ||
                    await _unitRepo.AnyAsync(u => u.CurrencyId == currency.CurrencyId) ||
                    await _orderDetailRepo.AnyAsync(d => d.CurrencyId == currency.CurrencyId) ||
                    await _purchaseRepo.AnyAsync(p => p.CurrencyId == currency.CurrencyId) ||
                    await _purchaseReturnRepo.AnyAsync(pr => pr.CurrencyId == currency.CurrencyId) ||
                    await _cashRepo.AnyAsync(ct => ct.CurrencyId == currency.CurrencyId);

                if (hasHistory)
                    return Result<bool>.Failure(
                        "لا يمكن تغيير رمز العملة (CurrencyCode) بعد ارتباطها بسجلات أو أسعار صرف أو فواتير؛ يمكنك تعديل الاسم والرمز المختصر فقط.", 409);
            }

            currency.CurrencyCode = normalizedCode;
            currency.CurrencyName = normalizedName;
            currency.Symbol = normalizedSymbol;
            currency.LastModified = _dateTime.Now;
            currency.UserModified = adminId;

            await _currencyRepo.SaveChangesAsync();

            return Result<bool>.Success(true, 200, "تم تحديث بيانات العملة بنجاح.");
        }
    }
}
