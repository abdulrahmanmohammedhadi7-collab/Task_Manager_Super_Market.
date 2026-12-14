using System.Linq.Expressions;
using Application.Features.Suppliers.Commands.CreateSupplierPayment;
using Application.Interfaces.Persistence;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Suppliers.Commands.CreateSupplierPayment;

public class CreateSupplierPaymentValidatorTests
{
    private readonly Mock<IGenericRepository<CashTransaction>> _cashRepoMock;
    private readonly CreateSupplierPaymentValidator _validator;

    public CreateSupplierPaymentValidatorTests()
    {
        _cashRepoMock = new Mock<IGenericRepository<CashTransaction>>();
        _cashRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>()))
            .ReturnsAsync(false);

        _validator = new CreateSupplierPaymentValidator(_cashRepoMock.Object);
    }

    // يفحص نجاح التحقق بالكامل عند إرسال سند صرف مورد صالح
    [Fact]
    public async Task ValidateAsync_WhenCommandIsValid_ShouldBeValid()
    {
        var result = await _validator.ValidateAsync(CreateValidCommand());
        result.IsValid.Should().BeTrue();
    }

    // يفحص رفض السند إذا كان IdempotencyKey فارغاً أو رقم المورد أو العملة أو الوردية غير صالح
    [Fact]
    public async Task ValidateAsync_WhenCoreIdsAreInvalid_ShouldFail()
    {
        (await _validator.ValidateAsync(CreateValidCommand() with { IdempotencyKey = Guid.Empty })).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(CreateValidCommand() with { SupplierId = 0 })).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(CreateValidCommand() with { CurrencyId = 0 })).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(CreateValidCommand() with { PeriodId = 0 })).Errors.Should().Contain(e => e.PropertyName == nameof(CreateSupplierPaymentCommand.PeriodId));
    }

    // يفحص رفض سعر الصرف المخالف لـ 1 عندما تكون العملة يمنياً (YER)
    [Fact]
    public async Task ValidateAsync_WhenCurrencyIsYERAndExchangeRateNot1_ShouldFail()
    {
        var result = await _validator.ValidateAsync(CreateValidCommand() with { CurrencyId = CurrencyConsts.YER, ExchangeRate = 140m });
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains("اليمني"));
    }

    // يفحص رفض SpecificInvoiceIdsToPay عند احتوائها على أرقام مكررة أو غير صالحة
    [Fact]
    public async Task ValidateAsync_WhenSpecificInvoiceIdsHasDuplicatesOrInvalidId_ShouldFail()
    {
        (await _validator.ValidateAsync(CreateValidCommand() with { SpecificInvoiceIdsToPay = new[] { 10, 10 } })).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(CreateValidCommand() with { SpecificInvoiceIdsToPay = new[] { 10, 0 } })).IsValid.Should().BeFalse();
    }

    // يفحص منع تكرار نفس رقم المرجع داخل نفس السند (مع تجاهل المسافات وحالة الأحرف) أو عند وجوده مسبقاً في قاعدة البيانات
    [Fact]
    public async Task ValidateAsync_WhenReferenceIsDuplicatedInRequestOrDatabase_ShouldFail()
    {
        var dupCmd = CreateValidCommand() with
        {
            Payments = new[]
            {
                new SupplierPaymentLineDto(PaymentMethodConsts.BankTransfer, 4, 500m, "tr-1"),
                new SupplierPaymentLineDto(PaymentMethodConsts.BankTransfer, 4, 500m, "  TR-1  ")
            }
        };
        (await _validator.ValidateAsync(dupCmd)).Errors.Should().Contain(e => e.PropertyName == nameof(CreateSupplierPaymentCommand.Payments));

        _cashRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>())).ReturnsAsync(true);
        (await _validator.ValidateAsync(CreateValidCommand())).IsValid.Should().BeFalse();
    }

    private static CreateSupplierPaymentCommand CreateValidCommand() =>
        new(
            IdempotencyKey: Guid.NewGuid(),
            PeriodId: null,
            SupplierId: 10,
            CurrencyId: CurrencyConsts.YER,
            ExchangeRate: 1m,
            Notes: "سداد مورد",
            Payments: new[] { new SupplierPaymentLineDto(PaymentMethodConsts.BankTransfer, 4, 1_000m, "TR-100") });
}