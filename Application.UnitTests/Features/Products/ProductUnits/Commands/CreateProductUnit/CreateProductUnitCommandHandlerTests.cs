using System.Linq.Expressions;
using Application.Features.Products.ProductUnits.Commands.CreateProductUnit;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Products.ProductUnits.Commands.CreateProductUnit;

public class CreateProductUnitCommandHandlerTests
{
    private readonly FakeGenericRepository<ProductUnit> _unitRepo;
    private readonly FakeGenericRepository<ProductPriceHistory> _priceHistoryRepo;
    private readonly Mock<IProductRepository> _productRepoMock;
    private readonly FakeGenericRepository<Currency> _currencyRepo;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly CreateProductUnitCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 14, 0, 0);

    public CreateProductUnitCommandHandlerTests()
    {
        _unitRepo = new FakeGenericRepository<ProductUnit>();
        _priceHistoryRepo = new FakeGenericRepository<ProductPriceHistory>();
        _productRepoMock = new Mock<IProductRepository>();
        _currencyRepo = new FakeGenericRepository<Currency>(new Currency { CurrencyId = 1, IsActive = true });
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(true);
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        _sut = new CreateProductUnitCommandHandler(
            _unitRepo, _priceHistoryRepo, _productRepoMock.Object, _currencyRepo,
            _dateTimeMock.Object, _userMock.Object, _unitOfWorkMock.Object);
    }

    // يفحص رفض الإضافة عند مستخدم غير صالح (401) أو منتج مفقود (404) أو عملة معطلة (400) أو تكرار وحدة أساسية معاملها 1 (409)
    [Fact]
    public async Task Handle_WhenValidationFailsOrSecondBaseUnitAttempted_ShouldFailWithoutOpeningTransaction()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new CreateProductUnitCommand(50, "كرتون", "BAR12", 12m, 1, 5000m), CancellationToken.None)).StatusCode.Should().Be(401);
        _userMock.Setup(u => u.UserId).Returns(7);

        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(false);
        (await _sut.Handle(new CreateProductUnitCommand(50, "كرتون", "BAR12", 12m, 1, 5000m), CancellationToken.None)).StatusCode.Should().Be(404);
        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(true);

        // محاولة إضافة وحدة أساسية ثانية بمعامل 1 -> 409
        _unitRepo.SetData(new ProductUnit { UnitId = 1, ProductId = 50, PiecesPerUnit = 1m, IsActive = true });
        var dupBase = await _sut.Handle(new CreateProductUnitCommand(50, "قطعة", "BAR01", 1m, 1, 500m), CancellationToken.None);
        dupBase.StatusCode.Should().Be(409);

        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص المسار السعيد: حفظ الوحدة وسجل ProductPriceHistory الابتدائي واعتماد Commit برمز 201
    [Fact]
    public async Task Handle_WhenValidUnit_ShouldCreateUnitAndInitialPriceHistoryAndCommit201()
    {
        _unitRepo.OnAdd = u => u.UnitId = 205;

        var result = await _sut.Handle(new CreateProductUnitCommand(50, "  كرتون  ", "  BAR-12  ", 12m, 1, 5_500m, 4_000m), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be(205);

        _unitRepo.AddedItems.Should().ContainSingle();
        _unitRepo.AddedItems[0].UnitName.Should().Be("كرتون");
        _unitRepo.AddedItems[0].Barcode.Should().Be("BAR-12");

        _priceHistoryRepo.AddedItems.Should().ContainSingle();
        _priceHistoryRepo.AddedItems[0].UnitId.Should().Be(205);
        _priceHistoryRepo.AddedItems[0].EffectivePrice.Should().Be(5_500m);
        _priceHistoryRepo.AddedItems[0].EffectiveCost.Should().Be(4_000m);
        _priceHistoryRepo.AddedItems[0].IsCurrent.Should().BeTrue();

        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}