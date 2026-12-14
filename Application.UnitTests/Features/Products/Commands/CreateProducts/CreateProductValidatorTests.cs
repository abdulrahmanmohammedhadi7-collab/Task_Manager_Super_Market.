using System.Linq.Expressions;
using Application.Features.Products.Commands.CreateProducts;
using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Products.Commands.CreateProducts;

public class CreateProductValidatorTests
{
    private readonly Mock<IProductRepository> _productRepoMock;
    private readonly Mock<IGenericRepository<ProductUnit>> _unitRepoMock;
    private readonly CreateProductValidator _validator;

    public CreateProductValidatorTests()
    {
        _productRepoMock = new Mock<IProductRepository>();
        _unitRepoMock = new Mock<IGenericRepository<ProductUnit>>();

        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(false);
        _unitRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<ProductUnit, bool>>>())).ReturnsAsync(false);

        _validator = new CreateProductValidator(_productRepoMock.Object, _unitRepoMock.Object);
    }

    // يفحص نجاح التحقق عند إرسال منتج صالح بوحدة أساسية واحدة (معامل 1) ووحدة فرعية (كرتون معامل 12)
    [Fact]
    public async Task ValidateAsync_WhenCommandIsValid_ShouldBeValid()
    {
        (await _validator.ValidateAsync(CreateValidCommand())).IsValid.Should().BeTrue();
    }

    // يفحص اشتراط وجود وحدة أساسية واحدة بالضبط بمعامل تحويل 1 (رفض عدم وجودها ورفض وجود وحدتين بمعامل 1)
    [Fact]
    public async Task ValidateAsync_WhenBaseUnitCountIsNotExactlyOne_ShouldFailOnUnits()
    {
        // لا توجد وحدة بمعامل 1
        var noBase = CreateValidCommand() with
        {
            Units = new[] { new CreateProductInitialUnitDto("كرتون", "BAR-12", 12m, 1, 5000m) }
        };
        (await _validator.ValidateAsync(noBase)).Errors.Should().Contain(e => e.PropertyName == nameof(CreateProductCommand.Units));

        // وحدتان بمعامل 1
        var twoBases = CreateValidCommand() with
        {
            Units = new[]
            {
                new CreateProductInitialUnitDto("حبة", "BAR-1", 1m, 1, 500m),
                new CreateProductInitialUnitDto("قطعة", "BAR-2", 1m, 1, 500m)
            }
        };
        (await _validator.ValidateAsync(twoBases)).Errors.Should().Contain(e => e.PropertyName == nameof(CreateProductCommand.Units));
    }

    // يفحص منع تكرار اسم الوحدة أو الباركود داخل نفس المنتج ومنع الباركود الذي يحتوي على مسافات
    [Fact]
    public async Task ValidateAsync_WhenDuplicateUnitNameOrBarcodeOrBarcodeHasSpaces_ShouldFail()
    {
        var dupName = CreateValidCommand() with
        {
            Units = new[]
            {
                new CreateProductInitialUnitDto("حبة", "BAR-1", 1m, 1, 500m),
                new CreateProductInitialUnitDto("حبة", "BAR-2", 12m, 1, 5000m)
            }
        };
        var dupBarcode = CreateValidCommand() with
        {
            Units = new[]
            {
                new CreateProductInitialUnitDto("حبة", "BAR-1", 1m, 1, 500m),
                new CreateProductInitialUnitDto("كرتون", "bar-1", 12m, 1, 5000m)
            }
        };
        var spacedBarcode = CreateValidCommand() with
        {
            Units = new[] { new CreateProductInitialUnitDto("حبة", "BAR 123", 1m, 1, 500m) }
        };

        (await _validator.ValidateAsync(dupName)).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(dupBarcode)).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(spacedBarcode)).IsValid.Should().BeFalse();
    }

    // يفحص رفض اسم منتج مكرر أو باركود مسجل مسبقاً في قاعدة البيانات
    [Fact]
    public async Task ValidateAsync_WhenProductNameOrBarcodeExistsInDatabase_ShouldFail()
    {
        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(true);
        (await _validator.ValidateAsync(CreateValidCommand())).IsValid.Should().BeFalse();

        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(false);
        _unitRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<ProductUnit, bool>>>())).ReturnsAsync(true);
        (await _validator.ValidateAsync(CreateValidCommand())).Errors.Should().Contain(e => e.ErrorMessage.Contains("الباركودات"));
    }

    private static CreateProductCommand CreateValidCommand() =>
        new(
            Name: "حليب المراعي",
            CategoryId: 5,
            SupplierId: 10,
            TaxClassId: 1,
            MinStockLevel: 10m,
            ImagePath: null,
            IsReturnable: true,
            IsQuickItem: false,
            Units: new[]
            {
                new CreateProductInitialUnitDto("حبة", "6281001", 1m, 1, 500m, 350m),
                new CreateProductInitialUnitDto("كرتون", "6281002", 12m, 1, 5500m, 4000m)
            });
}