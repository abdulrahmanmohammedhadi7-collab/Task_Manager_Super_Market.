using System.Linq.Expressions;
using Application.Features.PurchaseInvoices.PurchaseReturns.Commands.CreatePurchaseReturn;
using Application.Interfaces.Persistence;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.PurchaseInvoices.PurchaseReturns.Commands.CreatePurchaseReturn;

public class CreatePurchaseReturnValidatorTests
{
    private readonly Mock<IGenericRepository<CashTransaction>> _cashRepoMock;
    private readonly CreatePurchaseReturnValidator _validator;

    public CreatePurchaseReturnValidatorTests()
    {
        _cashRepoMock = new Mock<IGenericRepository<CashTransaction>>();
        _cashRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>()))
            .ReturnsAsync(false);

        _validator = new CreatePurchaseReturnValidator(_cashRepoMock.Object);
    }

    // يفحص نجاح التحقق بالكامل عند إرسال أمر مرتجع مشتريات صالح
    [Fact]
    public async Task ValidateAsync_WhenCommandIsValid_ShouldBeValid()
    {
        // Arrange
        var command = CreateValidCommand();

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    // يفحص رفض الأمر إذا كان مفتاح منع التكرار IdempotencyKey فارغاً
    [Fact]
    public async Task ValidateAsync_WhenIdempotencyKeyIsEmpty_ShouldFailOnIdempotencyKey()
    {
        // Arrange
        var command = CreateValidCommand() with { IdempotencyKey = Guid.Empty };

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreatePurchaseReturnCommand.IdempotencyKey));
    }

    // يفحص رفض الأمر إذا تم إرسال رقم وردية PeriodId يساوي صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public async Task ValidateAsync_WhenPeriodIdIsProvidedButInvalid_ShouldFailOnPeriodId(int periodId)
    {
        // Arrange
        var command = CreateValidCommand() with { PeriodId = periodId };

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreatePurchaseReturnCommand.PeriodId));
    }

    // يفحص رفض الأمر إذا كان رقم المرجع المالي مستخدماً مسبقاً في قاعدة البيانات
    [Fact]
    public async Task ValidateAsync_WhenCashRefundReferenceAlreadyExistsInDatabase_ShouldFail()
    {
        // Arrange
        _cashRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>()))
            .ReturnsAsync(true);

        var command = CreateValidCommand() with
        {
            CashRefundAccountId = 4,
            CashRefundMethodId = PaymentMethodConsts.BankTransfer,
            CashRefundReferenceNumber = "TR-555"
        };

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains("مستخدم مسبقاً"));
    }

    // يفحص رفض الأمر إذا كانت قائمة الأصناف فارغة أو بها تكرار لنفس DetailId
    [Fact]
    public async Task ValidateAsync_WhenItemsIsEmptyOrHasDuplicateDetailId_ShouldFailOnItems()
    {
        // Arrange
        var emptyCmd = CreateValidCommand() with { Items = Array.Empty<CreatePurchaseReturnItemDto>() };
        var duplicateCmd = CreateValidCommand() with
        {
            Items = new[]
            {
                new CreatePurchaseReturnItemDto(DetailId: 10, ReasonTypeId: 3, QuantityReturned: 1m),
                new CreatePurchaseReturnItemDto(DetailId: 10, ReasonTypeId: 3, QuantityReturned: 2m)
            }
        };

        // Act & Assert
        (await _validator.ValidateAsync(emptyCmd)).IsValid.Should().BeFalse();
        var dupResult = await _validator.ValidateAsync(duplicateCmd);
        dupResult.IsValid.Should().BeFalse();
        dupResult.Errors.Should().Contain(e => e.PropertyName == nameof(CreatePurchaseReturnCommand.Items));
    }

    // يفحص رفض السطر إذا كانت الكمية المرتجعة صفراً أو سالبة أو كان رقم السبب أو السطر غير صالح
    [Theory]
    [InlineData(0, 3, 1)]
    [InlineData(10, 0, 1)]
    [InlineData(10, 3, 0)]
    [InlineData(10, 3, -2)]
    public async Task ValidateAsync_WhenItemFieldsAreInvalid_ShouldFail(int detailId, int reasonId, decimal qty)
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            Items = new[] { new CreatePurchaseReturnItemDto(detailId, reasonId, qty) }
        };

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeFalse();
    }

    #region Helper

    private static CreatePurchaseReturnCommand CreateValidCommand() =>
        new(
            IdempotencyKey: Guid.NewGuid(),
            PurchaseInvoiceId: 200,
            LocationId: 1,
            PeriodId: null,
            CashRefundAccountId: null,
            CashRefundMethodId: null,
            CashRefundReferenceNumber: null,
            Notes: "مرتجع للمورد",
            Items: new[] { new CreatePurchaseReturnItemDto(DetailId: 10, ReasonTypeId: 3, QuantityReturned: 2m) });

    #endregion
}