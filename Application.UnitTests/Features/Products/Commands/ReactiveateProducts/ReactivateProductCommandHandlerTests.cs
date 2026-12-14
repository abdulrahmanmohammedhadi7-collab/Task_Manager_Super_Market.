using System.Linq.Expressions;
using Application.Features.Products.Commands.ReactiveateProducts;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Products.Commands.ReactiveateProducts;

public class ReactivateProductCommandHandlerTests
{
    private readonly Mock<IProductRepository> _productRepoMock;
    private readonly Mock<ISupplierRepository> _supplierRepoMock;
    private readonly Mock<IGenericRepository<Domain.Entities.TaxClass>> _taxRepoMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly ReactivateProductCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 13, 30, 0);

    public ReactivateProductCommandHandlerTests()
    {
        _productRepoMock = new Mock<IProductRepository>();
        _supplierRepoMock = new Mock<ISupplierRepository>();
        _taxRepoMock = new Mock<IGenericRepository<Domain.Entities.TaxClass>>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _productRepoMock.Setup(r => r.IsValidLeafCategoryAsync(It.IsAny<int>())).ReturnsAsync(true);
        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(false);
        _taxRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Domain.Entities.TaxClass, bool>>>())).ReturnsAsync(true);
        _supplierRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Supplier, bool>>>())).ReturnsAsync(true);

        _sut = new ReactivateProductCommandHandler(
            _productRepoMock.Object,
            _supplierRepoMock.Object,
            _taxRepoMock.Object,
            _dateTimeMock.Object,
            _userMock.Object);
    }

    // يفحص رفض التفعيل برمز 401/404/409 عند مستخدم غير صالح أو منتج غير موجود أو مفعّل بالفعل
    [Fact]
    public async Task Handle_WhenInvalidUserOrMissingOrAlreadyActive_ShouldReturnFailure()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new ReactivateProductCommand(50), CancellationToken.None)).StatusCode.Should().Be(401);
        _userMock.Setup(u => u.UserId).Returns(7);

        _productRepoMock.Setup(r => r.GetByIdAsync(50)).ReturnsAsync((Product?)null);
        (await _sut.Handle(new ReactivateProductCommand(50), CancellationToken.None)).StatusCode.Should().Be(404);

        _productRepoMock.Setup(r => r.GetByIdAsync(50)).ReturnsAsync(new Product { ProductId = 50, IsActive = true });
        (await _sut.Handle(new ReactivateProductCommand(50), CancellationToken.None)).StatusCode.Should().Be(409);
    }

    // يفحص رفض إعادة التفعيل عند تعطيل القسم النهائي أو فئة الضريبة أو المورد (400) أو وجود منتج فعال بنفس الاسم (409)
    [Fact]
    public async Task Handle_WhenDependenciesInactiveOrDuplicateActiveName_ShouldReturnFailureWithoutSaving()
    {
        var inactiveProduct = new Product { ProductId = 50, Name = "حليب", CategoryId = 5, TaxClassId = 1, SupplierId = 10, IsActive = false };
        _productRepoMock.Setup(r => r.GetByIdAsync(50)).ReturnsAsync(inactiveProduct);

        // قسم غير نهائي/موقوف -> 400
        _productRepoMock.Setup(r => r.IsValidLeafCategoryAsync(5)).ReturnsAsync(false);
        (await _sut.Handle(new ReactivateProductCommand(50), CancellationToken.None)).StatusCode.Should().Be(400);
        _productRepoMock.Setup(r => r.IsValidLeafCategoryAsync(5)).ReturnsAsync(true);

        // ضريبة موقوفة -> 400
        _taxRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Domain.Entities.TaxClass, bool>>>())).ReturnsAsync(false);
        (await _sut.Handle(new ReactivateProductCommand(50), CancellationToken.None)).StatusCode.Should().Be(400);
        _taxRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Domain.Entities.TaxClass, bool>>>())).ReturnsAsync(true);

        // مورد موقوف -> 400
        _supplierRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Supplier, bool>>>())).ReturnsAsync(false);
        (await _sut.Handle(new ReactivateProductCommand(50), CancellationToken.None)).StatusCode.Should().Be(400);
        _supplierRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Supplier, bool>>>())).ReturnsAsync(true);

        // اسم مكرر لمنتج فعال آخر -> 409
        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(true);
        (await _sut.Handle(new ReactivateProductCommand(50), CancellationToken.None)).StatusCode.Should().Be(409);

        _productRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص نجاح إعادة تفعيل منتج معطّل وتصفير بيانات التعطيل وتحديث بيانات التدقيق والحفظ
    [Fact]
    public async Task Handle_WhenAllChecksPass_ShouldReactivateResetFieldsAndSave()
    {
        var product = new Product
        {
            ProductId = 50,
            Name = "حليب",
            CategoryId = 5,
            TaxClassId = 1,
            SupplierId = 10,
            IsActive = false,
            DeactivatedByUserId = 3,
            DeactivatedDate = _fixedNow.AddDays(-4)
        };
        _productRepoMock.Setup(r => r.GetByIdAsync(50)).ReturnsAsync(product);

        var result = await _sut.Handle(new ReactivateProductCommand(50), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        product.IsActive.Should().BeTrue();
        product.DeactivatedByUserId.Should().BeNull();
        product.DeactivatedDate.Should().BeNull();
        product.LastModified.Should().Be(_fixedNow);
        product.UserModified.Should().Be(7);
        _productRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}