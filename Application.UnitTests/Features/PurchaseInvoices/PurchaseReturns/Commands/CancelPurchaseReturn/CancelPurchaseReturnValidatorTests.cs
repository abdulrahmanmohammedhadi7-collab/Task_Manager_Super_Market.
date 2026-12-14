using Application.Features.PurchaseInvoices.PurchaseReturns.Commands.CancelPurchaseReturn;
using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.PurchaseInvoices.PurchaseReturns.Commands.CancelPurchaseReturn;

public class CancelPurchaseReturnValidatorTests
{
    private readonly Mock<IGenericRepository<PurchaseReturn>> _returnRepoMock;
    private readonly CancelPurchaseReturnValidator _validator;

    public CancelPurchaseReturnValidatorTests()
    {
        _returnRepoMock = new Mock<IGenericRepository<PurchaseReturn>>();

        _validator = new CancelPurchaseReturnValidator();
    }
    // يفحص نجاح التحقق عند إرسال رقم مرتجع مشتريات صالح وسبب إلغاء ضمن الحد المسموح
    [Fact]
    public void Validate_WhenCommandIsValid_ShouldBeValid()
    {
        // Arrange
        var command = new CancelPurchaseReturnCommand(PurchaseReturnId: 10, Reason: "إلغاء بالخطأ");

        // Act & Assert
        _validator.Validate(command).IsValid.Should().BeTrue();
    }

    // يفحص نجاح التحقق عند عدم إرسال سبب إلغاء (null أو فارغ)
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Validate_WhenReasonIsNullOrEmpty_ShouldBeValid(string? reason)
    {
        // Arrange
        var command = new CancelPurchaseReturnCommand(PurchaseReturnId: 10, Reason: reason);

        // Act & Assert
        _validator.Validate(command).IsValid.Should().BeTrue();
    }

    // يفحص رفض الأمر إذا كان رقم مرتجع المشتريات صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Validate_WhenPurchaseReturnIdIsInvalid_ShouldFailOnPurchaseReturnId(int returnId)
    {
        // Arrange
        var command = new CancelPurchaseReturnCommand(PurchaseReturnId: returnId);

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CancelPurchaseReturnCommand.PurchaseReturnId));
    }

    // يفحص قبول سبب الإلغاء عند 500 حرف بالضبط ورفضه عند تجاوز 500 حرف
    [Fact]
    public void Validate_WhenReasonExceeds500Chars_ShouldFailOnReason()
    {
        // Arrange
        var validBoundary = new CancelPurchaseReturnCommand(10, new string('س', 500));
        var invalidOver = new CancelPurchaseReturnCommand(10, new string('س', 501));

        // Act & Assert
        _validator.Validate(validBoundary).IsValid.Should().BeTrue();
        var invalidResult = _validator.Validate(invalidOver);
        invalidResult.IsValid.Should().BeFalse();
        invalidResult.Errors.Should().Contain(e => e.PropertyName == nameof(CancelPurchaseReturnCommand.Reason));
    }
}