using System.Linq.Expressions;
using Application.Features.Products.Commands.UpdateProducts;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Products.Commands.UpdateProducts;

public class UpdateProductCommandHandlerTests
{
    private readonly Mock<IProductRepository> _productRepoMock;
    private readonly Mock<ISupplierRepository> _supplierRepoMock;
    private readonly Mock<IGenericRepository<Domain.Entities.TaxClass>> _taxRepoMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly UpdateProductCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 12, 30, 0);

    public UpdateProductCommandHandlerTests()
    {
        _productRepoMock = new Mock<IProductRepository>();
        _supplierRepoMock = new Mock<ISupplierRepository>();
        _taxRepoMock = new Mock<IGenericRepository<Domain.Entities.TaxClass>>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _productRepoMock.Setup(r => r.IsValidLeafCategoryAsync(It.IsAny<int>())).ReturnsAsync(true);
        _supplierRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Supplier, bool>>>())).ReturnsAsync(true);
        _taxRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Domain.Entities.TaxClass, bool>>>())).ReturnsAsync(true);

        _sut = new UpdateProductCommandHandler(
            _productRepoMock.Object,
            _supplierRepoMock.Object,
            _taxRepoMock.Object,
            _dateTimeMock.Object,
            _userMock.Object);
    }

    // يفحص رفض التعديل برمز 401 للمستخدم غير الصالح و404 للمنتج غير الموجود و400 للمنتج المعطل أو القسم غير النهائي
    [Fact]
    public async Task Handle_WhenInvalidUserOrMissingOrInactiveOrBadCategory_ShouldFailWithoutSaving()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new UpdateProductCommand(50, "منتج", 5, 10, 1, 5m, null, true, false), CancellationToken.None)).StatusCode.Should().Be(401);
        _userMock.Setup(u => u.UserId).Returns(7);

        _productRepoMock.Setup(r => r.GetByIdAsync(50)).ReturnsAsync((Product?)null);
        (await _sut.Handle(new UpdateProductCommand(50, "منتج", 5, 10, 1, 5m, null, true, false), CancellationToken.None)).StatusCode.Should().Be(404);

        _productRepoMock.Setup(r => r.GetByIdAsync(50)).ReturnsAsync(new Product { ProductId = 50, IsActive = false });
        (await _sut.Handle(new UpdateProductCommand(50, "منتج", 5, 10, 1, 5m, null, true, false), CancellationToken.None)).StatusCode.Should().Be(400);

        _productRepoMock.Setup(r => r.GetByIdAsync(50)).ReturnsAsync(new Product { ProductId = 50, CategoryId = 5, TaxClassId = 1, IsActive = true });
        _productRepoMock.Setup(r => r.IsValidLeafCategoryAsync(6)).ReturnsAsync(false);
        (await _sut.Handle(new UpdateProductCommand(50, "منتج", CategoryId: 6, null, 1, 5m, null, true, false), CancellationToken.None)).StatusCode.Should().Be(400);

        _productRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص نجاح التعديل مع تخطي استعلامات القسم والمورد والضريبة إذا لم تتغير أرقامها
    [Fact]
    public async Task Handle_WhenForeignKeysUnchanged_ShouldUpdateFieldsWithoutExtraValidationQueries()
    {
        var product = new Product { ProductId = 50, Name = "قديم", CategoryId = 5, SupplierId = 10, TaxClassId = 1, IsActive = true };
        _productRepoMock.Setup(r => r.GetByIdAsync(50)).ReturnsAsync(product);

        var result = await _sut.Handle(
            new UpdateProductCommand(50, "  حليب معدل  ", 5, 10, 1, 20m, "  /img.png  ", false, true),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        product.Name.Should().Be("حليب معدل");
        product.MinStockLevel.Should().Be(20m);
        product.ImagePath.Should().Be("/img.png");
        product.IsReturnable.Should().BeFalse();
        product.IsQuickItem.Should().BeTrue();
        product.LastModified.Should().Be(_fixedNow);

        _productRepoMock.Verify(r => r.IsValidLeafCategoryAsync(It.IsAny<int>()), Times.Never);
        _supplierRepoMock.Verify(r => r.AnyAsync(It.IsAny<Expression<Func<Supplier, bool>>>()), Times.Never);
        _taxRepoMock.Verify(r => r.AnyAsync(It.IsAny<Expression<Func<Domain.Entities.TaxClass, bool>>>()), Times.Never);
        _productRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}