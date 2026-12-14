using System.Linq.Expressions;
using Application.Features.Products.ProductUnits.Commands.RaactiveProductUnit;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Products.ProductUnits.Commands.RaactiveProductUnit;

public class ReactivateProductUnitCommandHandlerTests
{
    private readonly FakeProductUnitRepository _unitRepo;
    private readonly Mock<IProductRepository> _productRepoMock;
    private readonly FakeGenericRepository<Currency> _currencyRepo;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly ReactivateProductUnitCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 15, 30, 0);

    public ReactivateProductUnitCommandHandlerTests()
    {
        _unitRepo = new FakeProductUnitRepository();
        _productRepoMock = new Mock<IProductRepository>();
        _currencyRepo = new FakeGenericRepository<Currency>(new Currency { CurrencyId = 1, IsActive = true });
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(true);

        _sut = new ReactivateProductUnitCommandHandler(
            _unitRepo, _productRepoMock.Object, _currencyRepo, _dateTimeMock.Object, _userMock.Object);
    }

    // يفحص رفض إعادة التفعيل عند تعطل المنتج الأب أو العملة (400)
    [Fact]
    public async Task Handle_WhenParentProductOrCurrencyInactive_ShouldReturn400WithoutSaving()
    {
        _unitRepo.SetData(new ProductUnit { UnitId = 10, ProductId = 50, CurrencyId = 1, UnitName = "كرتون", Barcode = "BAR-12", PiecesPerUnit = 12m, IsActive = false });

        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(false);
        (await _sut.Handle(new ReactivateProductUnitCommand(10), CancellationToken.None)).StatusCode.Should().Be(400);

        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(true);
        _currencyRepo.SetData();
        (await _sut.Handle(new ReactivateProductUnitCommand(10), CancellationToken.None)).StatusCode.Should().Be(400);

        _unitRepo.SaveChangesCallCount.Should().Be(0);
    }

    // يفحص حماية الفهارس الفريدة الثلاثة برمز 409: تكرار الباركود، تكرار اسم الوحدة لنفس المنتج، وتكرار الوحدة الأساسية (معامل 1)
    [Fact]
    public async Task Handle_WhenAnyOfThreeUniqueConstraintsConflicts_ShouldReturn409WithoutSaving()
    {
        var target = new ProductUnit { UnitId = 10, ProductId = 50, CurrencyId = 1, UnitName = "حبة", Barcode = "BAR-1", PiecesPerUnit = 1m, IsActive = false };

        // 1) تعارض باركود
        _unitRepo.SetData(target, new ProductUnit { UnitId = 20, ProductId = 99, UnitName = "غيره", Barcode = "BAR-1", PiecesPerUnit = 12m, IsActive = true });
        (await _sut.Handle(new ReactivateProductUnitCommand(10), CancellationToken.None)).ErrorMessage.Should().Contain("نفس الباركود");

        // 2) تعارض اسم الوحدة لنفس المنتج
        _unitRepo.SetData(target, new ProductUnit { UnitId = 21, ProductId = 50, UnitName = "حبة", Barcode = "BAR-OTHER", PiecesPerUnit = 6m, IsActive = true });
        (await _sut.Handle(new ReactivateProductUnitCommand(10), CancellationToken.None)).ErrorMessage.Should().Contain("بنفس الاسم");

        // 3) تعارض وحدة أساسية (معامل 1) لنفس المنتج
        _unitRepo.SetData(target, new ProductUnit { UnitId = 22, ProductId = 50, UnitName = "قطعة", Barcode = "BAR-BASE", PiecesPerUnit = 1m, IsActive = true });
        (await _sut.Handle(new ReactivateProductUnitCommand(10), CancellationToken.None)).ErrorMessage.Should().Contain("وحدة أساسية");

        _unitRepo.SaveChangesCallCount.Should().Be(0);
    }

    // يفحص نجاح إعادة تفعيل وحدة معطلة وتصفير حقول التعطيل والحفظ
    [Fact]
    public async Task Handle_WhenNoConflictsExist_ShouldReactivateAndSave()
    {
        var target = new ProductUnit
        {
            UnitId = 10,
            ProductId = 50,
            CurrencyId = 1,
            UnitName = "كرتون",
            Barcode = "BAR-12",
            PiecesPerUnit = 12m,
            IsActive = false,
            DeactivatedByUserId = 3,
            DeactivatedDate = _fixedNow.AddDays(-2)
        };
        _unitRepo.SetData(target);

        var result = await _sut.Handle(new ReactivateProductUnitCommand(10), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        target.IsActive.Should().BeTrue();
        target.DeactivatedByUserId.Should().BeNull();
        target.DeactivatedDate.Should().BeNull();
        target.LastModified.Should().Be(_fixedNow);
        target.UserModified.Should().Be(7);
        _unitRepo.SaveChangesCallCount.Should().Be(1);
    }

    private class FakeProductUnitRepository : FakeGenericRepository<ProductUnit>
    {
        public override Task<ProductUnit?> GetByIdAsync(int id) =>
            Task.FromResult(Store.FirstOrDefault(u => u.UnitId == id));
    }
}