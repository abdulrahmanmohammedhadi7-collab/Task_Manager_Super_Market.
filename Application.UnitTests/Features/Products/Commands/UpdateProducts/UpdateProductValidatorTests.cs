using System.Linq.Expressions;
using Application.Features.Products.Commands.UpdateProducts;
using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Products.Commands.UpdateProducts;

public class UpdateProductValidatorTests
{
    private readonly Mock<IProductRepository> _repoMock;
    private readonly UpdateProductValidator _validator;

    public UpdateProductValidatorTests()
    {
        _repoMock = new Mock<IProductRepository>();
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(false);
        _validator = new UpdateProductValidator(_repoMock.Object);
    }

    // يفحص نجاح التحقق لتعديل منتج ببيانات صالحة مع السماح بنفس الاسم للمنتج نفسه
    [Fact]
    public async Task ValidateAsync_WhenValid_ShouldBeValid()
    {
        var self = new Product { ProductId = 50, Name = "حليب المراعي", IsActive = true };
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>()))
            .ReturnsAsync((Expression<Func<Product, bool>> pred) => pred.Compile()(self));

        var cmd = new UpdateProductCommand(50, "حليب المراعي", 5, 10, 1, 10m, null, true, false);
        (await _validator.ValidateAsync(cmd)).IsValid.Should().BeTrue();
    }

    // يفحص رفض التعديل عند اسم مكرر لمنتج آخر فعال أو قيم غير صالحة
    [Fact]
    public async Task ValidateAsync_WhenDuplicateNameOrInvalidFields_ShouldFail()
    {
        (await _validator.ValidateAsync(new UpdateProductCommand(0, "حليب", 5, null, 1, 0m, null, true, false))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new UpdateProductCommand(50, "أب", 5, null, 1, 0m, null, true, false))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new UpdateProductCommand(50, "حليب", 5, null, 1, -1m, null, true, false))).IsValid.Should().BeFalse();

        var other = new Product { ProductId = 99, Name = "حليب المراعي", IsActive = true };
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>()))
            .ReturnsAsync((Expression<Func<Product, bool>> pred) => pred.Compile()(other));
        (await _validator.ValidateAsync(new UpdateProductCommand(50, "حليب المراعي", 5, null, 1, 0m, null, true, false))).IsValid.Should().BeFalse();
    }
}