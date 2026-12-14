using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using Domain.Entities_Views;
using MediatR;

namespace Application.Features.Currencies.Commands.DeactivateCurrency;

public class DeactivateCurrencyHandler : IRequestHandler<DeactivateCurrencyCommand, Result<bool>>
{
    private readonly IGenericRepository<Currency> _currencyRepo;
    private readonly ISupplierRepository _supplierRepo;
    private readonly ICustomerRepository _customerRepo;
    private readonly IGenericRepository<ProductUnit> _unitRepo;
    private readonly IFinancialAccountRepository _accountRepo;
    private readonly IGenericRepository<ViewSupplierFullDetails> _supplierViewRepo;
    private readonly IExchangeRateCacheService _exchangeCache;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _dateTime;

    public DeactivateCurrencyHandler(
        IGenericRepository<Currency> currencyRepo,
        ISupplierRepository supplierRepo,
        ICustomerRepository customerRepo,
        IGenericRepository<ProductUnit> unitRepo,
        IFinancialAccountRepository accountRepo,
        IGenericRepository<ViewSupplierFullDetails> supplierViewRepo,
        IExchangeRateCacheService exchangeCache,
        ICurrentUserService currentUser,
        IDateTimeProvider dateTime)
    {
        _currencyRepo = currencyRepo;
        _supplierRepo = supplierRepo;
        _customerRepo = customerRepo;
        _unitRepo = unitRepo;
        _accountRepo = accountRepo;
        _supplierViewRepo = supplierViewRepo;
        _exchangeCache = exchangeCache;
        _currentUser = currentUser;
        _dateTime = dateTime;
    }

    public async Task<Result<bool>> Handle(DeactivateCurrencyCommand request, CancellationToken cancellationToken)
    {
        int adminId = _currentUser.UserId;
        if (adminId <= 0)
            return Result<bool>.Failure("بيانات المستخدم غير صالحة.", 401);

        var currency = await _currencyRepo.GetTrackedAsync(c => c.CurrencyId == request.CurrencyId);
        if (currency == null)
            return Result<bool>.Failure("العملة المطلوبة غير موجودة.", 404);

        if (!currency.IsActive)
            return Result<bool>.Failure("العملة معطّلة مسبقاً.", 409);

        // 1. حماية العملة الأساسية (IsBase = true)
        if (currency.IsBase)
            return Result<bool>.Failure("لا يمكن تعطيل العملة الأساسية للنظام.", 409);

        // 2. فحص الموردين والعملاء الفعالين المرتبطين بها
        if (await _supplierRepo.AnyAsync(s => s.DefaultCurrencyId == currency.CurrencyId && s.IsActive))
            return Result<bool>.Failure("لا يمكن تعطيل العملة لوجود موردين فعالين يستخدمونها كعملة افتراضية.", 409);

        if (await _customerRepo.AnyAsync(c => c.DefaultCurrencyId == currency.CurrencyId && c.IsActive))
            return Result<bool>.Failure("لا يمكن تعطيل العملة لوجود عملاء فعالين مرتبطين بها.", 409);

        // 3. فحص وحدات المنتجات الفعالة المسعّرة بهذه العملة
        if (await _unitRepo.AnyAsync(u => u.CurrencyId == currency.CurrencyId && u.IsActive && u.Product.IsActive))
            return Result<bool>.Failure("لا يمكن تعطيل العملة لوجود وحدات منتجات فعالة مسعّرة بها.", 409);

        // 4. فحص الحسابات المالية الفعالة المرتبطة بهذه العملة
        if (await _accountRepo.AnyAsync(a => a.BaseCurrencyId == currency.CurrencyId && a.IsActive))
            return Result<bool>.Failure("لا يمكن تعطيل العملة لوجود حسابات مالية فعالة مرتبطة بها.", 409);

        // 5. فحص وجود مديونيات أو أرصدة افتتاحية مفتوحة لموردين بهذه العملة
        if (await _supplierViewRepo.AnyAsync(v => v.CurrencyID == currency.CurrencyId && (v.NetBalance != 0m || v.RemainingOpeningBalance > 0m)))
            return Result<bool>.Failure("لا يمكن تعطيل العملة لوجود مستحقات أو أرصدة مفتوحة لموردين بهذه العملة؛ يجب تسويتها أولاً.", 409);

        DateTime now = _dateTime.Now;
        currency.IsActive = false;
        currency.DeactivatedByUserId = adminId;
        currency.DeactivatedDate = now;
        currency.LastModified = now;
        currency.UserModified = adminId;

        await _currencyRepo.SaveChangesAsync();

        _exchangeCache.ClearCache();

        return Result<bool>.Success(true, 200, $"تم تعطيل العملة ({currency.CurrencyName}) بنجاح.");
    }
}