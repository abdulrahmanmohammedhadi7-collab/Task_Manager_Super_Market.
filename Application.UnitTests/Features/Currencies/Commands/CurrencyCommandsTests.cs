using System.Linq.Expressions;
using Application.Features.Currencies.Commands.CreateCurrency;
using Application.Features.Currencies.Commands.DeactivateCurrency;
using Application.Features.Currencies.Commands.ReactivateCurrency;
using Application.Features.Currencies.Commands.UpdateCurrency;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using Domain.Entities_Views;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Currencies;

public class CurrencyCommandsTests
{
    private readonly Mock<IGenericRepository<Currency>> _currencyRepoMock = new();
    private readonly Mock<IExchangeRateRepository> _rateRepoMock = new();
    private readonly Mock<ISupplierRepository> _supplierRepoMock = new();
    private readonly Mock<ICustomerRepository> _customerRepoMock = new();
    private readonly Mock<IOpeningBalanceRepository> _openingBalanceRepoMock = new();
    private readonly Mock<IGenericRepository<ProductUnit>> _unitRepoMock = new();
    private readonly Mock<IGenericRepository<OrderDetail>> _orderDetailRepoMock = new();
    private readonly Mock<IFinancialAccountRepository> _accountRepoMock = new();
    private readonly Mock<IGenericRepository<ViewSupplierFullDetails>> _suppViewRepoMock = new();
    private readonly Mock<IGenericRepository<CashTransaction>> _cashRepoMock = new();
    private readonly Mock<IGenericRepository<PurchaseInvoice>> _purchaseRepoMock = new();
    private readonly Mock<IGenericRepository<PurchaseReturn>> _purchaseReturnRepoMock = new();
    private readonly Mock<IExchangeRateCacheService> _cacheMock = new();
    private readonly Mock<ICurrentUserService> _userMock = new();
    private readonly Mock<IDateTimeProvider> _dateTimeMock = new();
    private readonly Mock<IUnitOfWork> _uowMock = new();

    private readonly DateTime _now = new(2026, 6, 1, 12, 0, 0);

    public CurrencyCommandsTests()
    {
        _userMock.Setup(u => u.UserId).Returns(1);
        _dateTimeMock.Setup(d => d.Now).Returns(_now);
    }

    // يفحص رفض CreateCurrencyValidator للرمز غير المكون من 3 أحرف إنجليزية أو الاسم القصير أو سعر الصرف الصفري
    [Fact]
    public async Task CreateCurrencyValidator_WhenInvalidInputs_ShouldFail()
    {
        var validator = new CreateCurrencyValidator(_currencyRepoMock.Object);
        var result = await validator.ValidateAsync(new CreateCurrencyCommand("EU", "ي", null, 0m));

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateCurrencyCommand.CurrencyCode));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateCurrencyCommand.CurrencyName));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateCurrencyCommand.InitialExchangeRate));
    }

    // يفحص رفض CreateCurrencyValidator و UpdateCurrencyValidator عند تكرار رمز أو اسم العملة
    [Fact]
    public async Task CurrencyValidators_WhenDuplicateCodeOrName_ShouldFail()
    {
        _currencyRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Currency, bool>>>())).ReturnsAsync(true);

        var createValidator = new CreateCurrencyValidator(_currencyRepoMock.Object);
        var r1 = await createValidator.ValidateAsync(new CreateCurrencyCommand("EUR", "يورو", "€", null));
        r1.IsValid.Should().BeFalse();

        var updateValidator = new UpdateCurrencyValidator(_currencyRepoMock.Object);
        var r2 = await updateValidator.ValidateAsync(new UpdateCurrencyCommand(9, "EUR", "يورو", "€"));
        r2.IsValid.Should().BeFalse();
    }

    // يفحص إنشاء عملة جديدة مع سعر صرف افتتاحي وتنظيف رمز العملة للأحرف الكبيرة ومسح الكاش
    [Fact]
    public async Task CreateCurrencyHandler_WithInitialRate_ShouldCreateCurrencyRateAndClearCache()
    {
        _currencyRepoMock.Setup(r => r.AddAsync(It.IsAny<Currency>()))
            .Callback<Currency>(c => c.CurrencyId = 9)
            .ReturnsAsync((Currency c) => c);

        var handler = new CreateCurrencyHandler(
            _currencyRepoMock.Object, _rateRepoMock.Object, _cacheMock.Object,
            _userMock.Object, _dateTimeMock.Object, _uowMock.Object);

        var result = await handler.Handle(new CreateCurrencyCommand("eur", "يورو أوروبي", "€", 1650m), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be(9);
        _rateRepoMock.Verify(r => r.AddAsync(It.Is<ExchangeRate>(e => e.CurrencyId == 9 && e.RateToLocal == 1650m && e.IsCurrent)), Times.Once);
        _cacheMock.Verify(c => c.ClearCache(), Times.Once);
        _uowMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص منع تعديل رمز العملة الأساسية أو أي عملة ارتبطت بعمليات سابقة (409)
    [Fact]
    public async Task UpdateCurrencyHandler_WhenChangingCodeOnBaseOrUsedCurrency_ShouldReturn409()
    {
        _currencyRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Currency, bool>>>()))
            .ReturnsAsync(new Currency { CurrencyId = 1, CurrencyCode = "YER", CurrencyName = "ريال يمني", IsBase = true, IsActive = true });

        var handler = new UpdateCurrencyHandler(
            _currencyRepoMock.Object, _rateRepoMock.Object, _supplierRepoMock.Object,
            _customerRepoMock.Object, _openingBalanceRepoMock.Object, _accountRepoMock.Object,
            _unitRepoMock.Object, _orderDetailRepoMock.Object, _cashRepoMock.Object,
            _purchaseRepoMock.Object, _purchaseReturnRepoMock.Object,
            _userMock.Object, _dateTimeMock.Object);

        var result = await handler.Handle(new UpdateCurrencyCommand(1, "USD", "ريال يمني", "ر.ي"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
    }

    // يفحص منع تعطيل العملة الأساسية أو العملة المرتبطة بمورد أو وحدة منتج أو حساب مالي أو مديونية مفتوحة (409)
    [Fact]
    public async Task DeactivateCurrencyHandler_WhenBaseOrLinkedToActiveEntities_ShouldReturn409()
    {

        var handler = new DeactivateCurrencyHandler(
            _currencyRepoMock.Object, _supplierRepoMock.Object, _customerRepoMock.Object,
            _unitRepoMock.Object, _accountRepoMock.Object, _suppViewRepoMock.Object,
            _cacheMock.Object, _userMock.Object, _dateTimeMock.Object);

        _currencyRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Currency, bool>>>()))
            .ReturnsAsync(new Currency { CurrencyId = 1, CurrencyCode = "YER", CurrencyName = "ريال يمني", IsBase = true, IsActive = true });
        (await handler.Handle(new DeactivateCurrencyCommand(1), CancellationToken.None)).StatusCode.Should().Be(409);

        _currencyRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Currency, bool>>>()))
            .ReturnsAsync(new Currency { CurrencyId = 9, CurrencyCode = "EUR", CurrencyName = "يورو", IsBase = false, IsActive = true });
        _unitRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<ProductUnit, bool>>>())).ReturnsAsync(true);
        (await handler.Handle(new DeactivateCurrencyCommand(9), CancellationToken.None)).StatusCode.Should().Be(409);
    }

    // يفحص نجاح تعطيل ثم إعادة تفعيل عملة غير مرتبطة ومسح كاش أسعار الصرف في الحالتين
    [Fact]
    public async Task DeactivateAndReactivateCurrency_WhenUnlinked_ShouldToggleIsActiveAndClearCache()
    {
        var curr = new Currency { CurrencyId = 9, CurrencyCode = "EUR", CurrencyName = "يورو", IsBase = false, IsActive = true };
        _currencyRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Currency, bool>>>())).ReturnsAsync(curr);


        var deactHandler = new DeactivateCurrencyHandler(
            _currencyRepoMock.Object, _supplierRepoMock.Object, _customerRepoMock.Object,
            _unitRepoMock.Object, _accountRepoMock.Object, _suppViewRepoMock.Object,
            _cacheMock.Object, _userMock.Object, _dateTimeMock.Object);

        var r1 = await deactHandler.Handle(new DeactivateCurrencyCommand(9), CancellationToken.None);
        r1.IsSuccess.Should().BeTrue();
        curr.IsActive.Should().BeFalse();
        curr.DeactivatedByUserId.Should().Be(1);

        var reactHandler = new ReactivateCurrencyHandler(
            _currencyRepoMock.Object, _cacheMock.Object, _userMock.Object, _dateTimeMock.Object);

        var r2 = await reactHandler.Handle(new ReactivateCurrencyCommand(9), CancellationToken.None);
        r2.IsSuccess.Should().BeTrue();
        curr.IsActive.Should().BeTrue();
        curr.DeactivatedByUserId.Should().BeNull();
        _cacheMock.Verify(c => c.ClearCache(), Times.Exactly(2));
    }
}