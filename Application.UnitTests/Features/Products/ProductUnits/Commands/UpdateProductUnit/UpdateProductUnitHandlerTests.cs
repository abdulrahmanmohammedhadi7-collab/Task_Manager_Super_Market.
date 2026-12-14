using System.Linq.Expressions;
using Application.Features.Products.ProductUnits.Commands.UpdateProductUnit;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Products.ProductUnits.Commands.UpdateProductUnit;

public class UpdateProductUnitHandlerTests
{
    private readonly FakeGenericRepository<ProductUnit> _unitRepo;
    private readonly FakeGenericRepository<Currency> _currencyRepo;
    private readonly Mock<IProductRepository> _productRepoMock;
    private readonly FakeGenericRepository<ProductPriceHistory> _priceHistoryRepo;
    private readonly FakeGenericRepository<InventoryLog> _inventoryLogRepo;
    private readonly FakeGenericRepository<OrderDetail> _orderDetailRepo;
    private readonly FakeGenericRepository<PurchaseInvoiceDetail> _purchaseDetailRepo;
    private readonly FakeGenericRepository<TransferDetail> _transferDetailRepo;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;

    private readonly UpdateProductUnitHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 14, 30, 0);

    public UpdateProductUnitHandlerTests()
    {
        _unitRepo = new FakeGenericRepository<ProductUnit>();
        _currencyRepo = new FakeGenericRepository<Currency>(new Currency { CurrencyId = 1, IsActive = true });
        _productRepoMock = new Mock<IProductRepository>();
        _priceHistoryRepo = new FakeGenericRepository<ProductPriceHistory>();
        _inventoryLogRepo = new FakeGenericRepository<InventoryLog>();
        _orderDetailRepo = new FakeGenericRepository<OrderDetail>();
        _purchaseDetailRepo = new FakeGenericRepository<PurchaseInvoiceDetail>();
        _transferDetailRepo = new FakeGenericRepository<TransferDetail>();
        _userMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(true);

        _sut = new UpdateProductUnitHandler(
            _unitRepo, _currencyRepo, _productRepoMock.Object, _priceHistoryRepo,
            _inventoryLogRepo, _orderDetailRepo, _purchaseDetailRepo,
            _userMock.Object, _unitOfWorkMock.Object, _transferDetailRepo, _dateTimeMock.Object);
    }

    // يفحص منع تغيير معامل التحويل أو المنتج الأب برمز 409 إذا سبق استخدام الوحدة في أي فاتورة أو حركة مخزنية
    [Fact]
    public async Task Handle_WhenChangingPiecesPerUnitOnUnitUsedInOrders_ShouldReturn409Failure()
    {
        _unitRepo.SetData(new ProductUnit { UnitId = 10, ProductId = 50, PiecesPerUnit = 12m, CurrencyId = 1, SalePrice = 5000m, IsActive = true });
        _orderDetailRepo.SetData(new OrderDetail { UnitId = 10 });

        var result = await _sut.Handle(new UpdateProductUnitCommand(10, 50, "كرتون", "BAR-12", PiecesPerUnit: 24m, 1, 5000m), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("سبق استخدامها");
    }

    // يفحص منع تغيير معامل الوحدة الأساسية الوحيدة (1) ومنع تحويل وحدة أخرى إلى معامل 1 إذا وُجدت وحدة أساسية للمنتج (اختبار للإصلاحين #1 و #2)
    [Fact]
    public async Task Handle_WhenViolatingOneBaseUnitPerProductRule_ShouldReturn409Failure()
    {
        // 1) محاولة تغيير الوحدة الأساسية من 1 إلى 12
        _unitRepo.SetData(new ProductUnit { UnitId = 1, ProductId = 50, PiecesPerUnit = 1m, CurrencyId = 1, SalePrice = 500m, IsActive = true });
        (await _sut.Handle(new UpdateProductUnitCommand(1, 50, "كرتون", "BAR-1", PiecesPerUnit: 12m, 1, 500m), CancellationToken.None)).StatusCode.Should().Be(409);

        // 2) محاولة تغيير كرتون (12) إلى 1 بينما توجد وحدة أساسية (1)
        var carton = new ProductUnit { UnitId = 2, ProductId = 50, PiecesPerUnit = 12m, CurrencyId = 1, SalePrice = 5000m, IsActive = true };
        var baseUnit = new ProductUnit { UnitId = 1, ProductId = 50, PiecesPerUnit = 1m, CurrencyId = 1, SalePrice = 500m, IsActive = true };
        _unitRepo.SetData(carton, baseUnit);
        (await _sut.Handle(new UpdateProductUnitCommand(2, 50, "حبة2", "BAR-2", PiecesPerUnit: 1m, 1, 500m), CancellationToken.None)).StatusCode.Should().Be(409);
    }

    // يفحص عند تغير سعر البيع: إغلاق السجل القديم في ProductPriceHistory وفتح سجل جديد بنفس التكلفة المحفوظة وقص مسافات الاسم والباركود واعتماد Commit
    [Fact]
    public async Task Handle_WhenSalePriceChanges_ShouldCloseOldPriceHistoryCreateNewPreservingCostAndCommit()
    {
        var unit = new ProductUnit { UnitId = 10, ProductId = 50, UnitName = "كرتون", Barcode = "BAR-12", PiecesPerUnit = 12m, CurrencyId = 1, SalePrice = 5_000m, IsActive = true };
        var oldHist = new ProductPriceHistory { UnitId = 10, EffectivePrice = 5_000m, EffectiveCost = 3_800m, ChangeDate = _fixedNow.AddDays(-5), IsCurrent = true, IsActive = true };
        _unitRepo.SetData(unit);
        _priceHistoryRepo.SetData(oldHist);

        var result = await _sut.Handle(new UpdateProductUnitCommand(10, 50, "  كرتون كبير  ", "  BAR-12  ", 12m, 1, SalePrice: 5_500m), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        unit.UnitName.Should().Be("كرتون كبير");
        unit.Barcode.Should().Be("BAR-12");
        unit.SalePrice.Should().Be(5_500m);
        unit.LastModified.Should().Be(_fixedNow);

        oldHist.IsCurrent.Should().BeFalse();
        oldHist.EndDate.Should().Be(_fixedNow);

        _priceHistoryRepo.AddedItems.Should().ContainSingle();
        _priceHistoryRepo.AddedItems[0].EffectivePrice.Should().Be(5_500m);
        _priceHistoryRepo.AddedItems[0].EffectiveCost.Should().Be(3_800m); // حفظ التكلفة كما هي
        _priceHistoryRepo.AddedItems[0].IsCurrent.Should().BeTrue();

        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص عدم إضافة أي سجل في ProductPriceHistory إذا لم يتغير سعر البيع
    [Fact]
    public async Task Handle_WhenSalePriceUnchanged_ShouldNotTouchPriceHistory()
    {
        var unit = new ProductUnit { UnitId = 10, ProductId = 50, UnitName = "كرتون", Barcode = "BAR-12", PiecesPerUnit = 12m, CurrencyId = 1, SalePrice = 5_000m, IsActive = true };
        _unitRepo.SetData(unit);

        var result = await _sut.Handle(new UpdateProductUnitCommand(10, 50, "كرتون محدث", "BAR-12", 12m, 1, SalePrice: 5_000m), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _priceHistoryRepo.AddedItems.Should().BeEmpty();
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}