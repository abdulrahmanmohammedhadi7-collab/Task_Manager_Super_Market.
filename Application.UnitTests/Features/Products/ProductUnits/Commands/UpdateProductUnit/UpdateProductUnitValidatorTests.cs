using System.Linq.Expressions;
using Application.Features.Products.ProductUnits.Commands.UpdateProductUnit;
using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Products.ProductUnits.Commands.UpdateProductUnit;

public class UpdateProductUnitValidatorTests
{
    private readonly Mock<IGenericRepository<ProductUnit>> _repoMock;
    private readonly UpdateProductUnitValidator _validator;

    public UpdateProductUnitValidatorTests()
    {
        _repoMock = new Mock<IGenericRepository<ProductUnit>>();
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<ProductUnit, bool>>>())).ReturnsAsync(false);
        _validator = new UpdateProductUnitValidator(_repoMock.Object);
    }

    // يفحص قبول تعديل وحدة صالحة مع السماح بنفس الاسم والباركود لنفس الوحدة نفسها
    [Fact]
    public async Task ValidateAsync_WhenSameUnitKeepsOwnNameAndBarcode_ShouldBeValid()
    {
        var self = new ProductUnit { UnitId = 10, ProductId = 50, UnitName = "كرتون", Barcode = "BAR-12", IsActive = true };
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<ProductUnit, bool>>>()))
            .ReturnsAsync((Expression<Func<ProductUnit, bool>> pred) => pred.Compile()(self));

        var result = await _validator.ValidateAsync(new UpdateProductUnitCommand(10, 50, "كرتون", "BAR-12", 12m, 1, 5_500m));
        result.IsValid.Should().BeTrue();
    }

    // يفحص رفض التعديل عند تكرار الباركود لوحدة أخرى فعالة أو قيم غير صالحة
    [Fact]
    public async Task ValidateAsync_WhenDuplicateBarcodeOnAnotherUnitOrInvalidFields_ShouldFail()
    {
        (await _validator.ValidateAsync(new UpdateProductUnitCommand(0, 50, "كرتون", "BAR-12", 12m, 1, 500m))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new UpdateProductUnitCommand(10, 50, "كرتون", "BAR 12", 12m, 1, 500m))).IsValid.Should().BeFalse();

        var other = new ProductUnit { UnitId = 99, ProductId = 50, UnitName = "شدة", Barcode = "BAR-12", IsActive = true };
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<ProductUnit, bool>>>()))
            .ReturnsAsync((Expression<Func<ProductUnit, bool>> pred) => pred.Compile()(other));
        (await _validator.ValidateAsync(new UpdateProductUnitCommand(10, 50, "كرتون", "BAR-12", 12m, 1, 500m))).IsValid.Should().BeFalse();
    }
}