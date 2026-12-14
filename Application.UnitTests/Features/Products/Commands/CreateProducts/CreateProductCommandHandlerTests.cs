using System.Linq.Expressions;
using Application.Features.Products.Commands.CreateProducts;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Products.Commands.CreateProducts;

public class CreateProductCommandHandlerTests
{
    private readonly Mock<IProductRepository> _productRepoMock;
    private readonly FakeGenericRepository<ProductUnit> _unitRepo;
    private readonly FakeGenericRepository<ProductPriceHistory> _priceHistoryRepo;
    private readonly Mock<ISupplierRepository> _supplierRepoMock;
    private readonly FakeGenericRepository<Domain.Entities.TaxClass> _taxRepo;
    private readonly FakeGenericRepository<Currency> _currencyRepo;
    private readonly Mock<ISettingsCacheService> _settingsCacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;

    private readonly CreateProductCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 12, 0, 0);

    public CreateProductCommandHandlerTests()
    {
        _productRepoMock = new Mock<IProductRepository>();
        _unitRepo = new FakeGenericRepository<ProductUnit>();
        _priceHistoryRepo = new FakeGenericRepository<ProductPriceHistory>();
        _supplierRepoMock = new Mock<ISupplierRepository>();
        _taxRepo = new FakeGenericRepository<Domain.Entities.TaxClass>(new Domain.Entities.TaxClass { TaxClassId = 1, IsActive = true });
        _currencyRepo = new FakeGenericRepository<Currency>(
            new Currency { CurrencyId = 1, IsActive = true },
            new Currency { CurrencyId = 3, IsActive = true });
        _settingsCacheMock = new Mock<ISettingsCacheService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _productRepoMock.Setup(r => r.IsValidLeafCategoryAsync(It.IsAny<int>())).ReturnsAsync(true);
        _supplierRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Supplier, bool>>>())).ReturnsAsync(true);
        _settingsCacheMock.Setup(s => s.GetDecimalAsync(SettingKeys.DefaultMinStock, It.IsAny<decimal>(), It.IsAny<CancellationToken>())).ReturnsAsync(15m);
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        _sut = new CreateProductCommandHandler(
            _productRepoMock.Object,
            _unitRepo,
            _priceHistoryRepo,
            _supplierRepoMock.Object,
            _taxRepo,
            _currencyRepo,
            _settingsCacheMock.Object,
            _dateTimeMock.Object,
            _userMock.Object,
            _unitOfWorkMock.Object);
    }

    // يفحص رفض الإنشاء برمز 401 عند معرف مستخدم غير صالح، و400 عند فشل فحص القسم النهائي أو المورد أو الضريبة أو العملة
    [Fact]
    public async Task Handle_WhenMasterValidationFails_ShouldReturnFailureWithoutOpeningTransaction()
    {
        // 401 user
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(CreateValidCommand(), CancellationToken.None)).StatusCode.Should().Be(401);
        _userMock.Setup(u => u.UserId).Returns(7);

        // Invalid leaf category
        _productRepoMock.Setup(r => r.IsValidLeafCategoryAsync(5)).ReturnsAsync(false);
        (await _sut.Handle(CreateValidCommand(), CancellationToken.None)).ErrorMessage.Should().Contain("قسماً نهائياً");
        _productRepoMock.Setup(r => r.IsValidLeafCategoryAsync(5)).ReturnsAsync(true);

        // Inactive supplier
        _supplierRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Supplier, bool>>>())).ReturnsAsync(false);
        (await _sut.Handle(CreateValidCommand(), CancellationToken.None)).ErrorMessage.Should().Contain("المورد");
        _supplierRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Supplier, bool>>>())).ReturnsAsync(true);

        // Inactive tax class
        _taxRepo.SetData();
        (await _sut.Handle(CreateValidCommand(), CancellationToken.None)).ErrorMessage.Should().Contain("الضريبة");
        _taxRepo.SetData(new Domain.Entities.TaxClass { TaxClassId = 1, IsActive = true });

        // Inactive currency
        _currencyRepo.SetData(new Currency { CurrencyId = 1, IsActive = false });
        (await _sut.Handle(CreateValidCommand(), CancellationToken.None)).ErrorMessage.Should().Contain("العملات");

        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص المسار السعيد: جلب DefaultMinStock من الإعدادات عند MinStockLevel = null، إنشاء المنتج + الوحدتين + سجلي ProductPriceHistory واعتماد Commit برمز 201
    [Fact]
    public async Task Handle_WhenValidProductWithNullMinStock_ShouldUseDefaultMinStockCreateUnitsAndPriceHistoriesAndCommit201()
    {
        Product? savedProduct = null;
        _productRepoMock
            .Setup(r => r.AddAsync(It.IsAny<Product>()))
            .Callback<Product>(p => { p.ProductId = 50; savedProduct = p; })
            .ReturnsAsync((Product p) => p);

        int unitIdSeq = 100;
        _unitRepo.OnAdd = u => u.UnitId = ++unitIdSeq;

        var cmd = CreateValidCommand() with { Name = "  حليب طازج  ", MinStockLevel = null };

        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be(50);

        savedProduct!.Name.Should().Be("حليب طازج");
        savedProduct.MinStockLevel.Should().Be(15m); // من SettingsCache

        _unitRepo.AddedItems.Should().HaveCount(2);
        _unitRepo.AddedItems[0].ProductId.Should().Be(50);
        _unitRepo.AddedItems[0].UnitId.Should().Be(101);
        _unitRepo.AddedItems[1].UnitId.Should().Be(102);

        _priceHistoryRepo.AddedItems.Should().HaveCount(2);
        _priceHistoryRepo.AddedItems[0].UnitId.Should().Be(101);
        _priceHistoryRepo.AddedItems[0].EffectivePrice.Should().Be(500m);
        _priceHistoryRepo.AddedItems[0].EffectiveCost.Should().Be(350m);
        _priceHistoryRepo.AddedItems[0].IsCurrent.Should().BeTrue();
        _priceHistoryRepo.AddedItems[0].EndDate.Should().BeNull();

        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص عمل Rollback وإرجاع خطأ 500 عند حدوث استثناء مفاجئ أثناء الحفظ
    [Fact]
    public async Task Handle_WhenExceptionOccursInsideTransaction_ShouldRollbackAndReturn500()
    {
        _unitOfWorkMock
            .Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("DB Failure"));

        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(500);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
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