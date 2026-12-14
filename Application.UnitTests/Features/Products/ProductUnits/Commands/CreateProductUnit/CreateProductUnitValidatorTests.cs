using System.Linq.Expressions;
using Application.Features.Products.ProductUnits.Commands.CreateProductUnit;
using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Products.ProductUnits.Commands.CreateProductUnit;

public class CreateProductUnitValidatorTests
{
    private readonly Mock<IGenericRepository<ProductUnit>> _unitRepoMock;
    private readonly CreateProductUnitValidator _validator;

    public CreateProductUnitValidatorTests()
    {
        _unitRepoMock = new Mock<IGenericRepository<ProductUnit>>();
        _unitRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<ProductUnit, bool>>>())).ReturnsAsync(false);
        _validator = new CreateProductUnitValidator(_unitRepoMock.Object);
    }

    // يفحص نجاح التحقق عند إرسال بيانات وحدة منتج صالحة
    [Fact]
    public async Task ValidateAsync_WhenCommandIsValid_ShouldBeValid()
    {
        var cmd = new CreateProductUnitCommand(50, "كرتون", "62810099", 12m, 1, 5_500m, 4_000m);
        (await _validator.ValidateAsync(cmd)).IsValid.Should().BeTrue();
    }

    // يفحص رفض الوحدة عند قيم غير صالحة أو باركود يحتوي مسافات أو باركود/اسم مكرر في قاعدة البيانات
    [Fact]
    public async Task ValidateAsync_WhenFieldsOrDuplicatesAreInvalid_ShouldFail()
    {
        (await _validator.ValidateAsync(new CreateProductUnitCommand(0, "كرتون", "628100", 12m, 1, 500m))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateProductUnitCommand(50, "أ", "628100", 12m, 1, 500m))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateProductUnitCommand(50, "كرتون", "628 100", 12m, 1, 500m))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateProductUnitCommand(50, "كرتون", "628100", 0m, 1, 500m))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateProductUnitCommand(50, "كرتون", "628100", 12m, 1, -1m))).IsValid.Should().BeFalse();

        _unitRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<ProductUnit, bool>>>())).ReturnsAsync(true);
        (await _validator.ValidateAsync(new CreateProductUnitCommand(50, "كرتون", "628100", 12m, 1, 500m))).IsValid.Should().BeFalse();
    }
}