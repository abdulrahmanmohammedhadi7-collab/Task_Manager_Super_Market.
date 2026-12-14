using System.Linq.Expressions;
using Application.Features.Inventory.Commands.AdjustInventoryStock;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Inventory.Commands.AdjustInventoryStock;

public class AdjustInventoryStockCommandHandlerTests
{
    private readonly Mock<ILocationRepository> _locationRepoMock;
    private readonly FakeGenericRepository<ProductUnit> _unitRepo;
    private readonly FakeGenericRepository<InventoryReason> _reasonRepo;
    private readonly FakeGenericRepository<InventoryBalance> _balanceRepo;
    private readonly FakeGenericRepository<InventoryLog> _logRepo;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly AdjustInventoryStockCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 29, 13, 0, 0);

    public AdjustInventoryStockCommandHandlerTests()
    {
        _locationRepoMock = new Mock<ILocationRepository>();
        _unitRepo = new FakeGenericRepository<ProductUnit>(new ProductUnit
        {
            UnitId = 2,
            ProductId = 50,
            PiecesPerUnit = 6m,
            IsActive = true,
            Product = new Product { Name = "عصير طازج", IsActive = true }
        });
        _reasonRepo = new FakeGenericRepository<InventoryReason>(new InventoryReason
        {
            ReasonTypeId = 6,
            IsActive = true,
            IsAdjustmentAllowed = true
        });
        _balanceRepo = new FakeGenericRepository<InventoryBalance>();
        _logRepo = new FakeGenericRepository<InventoryLog>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _locationRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Location, bool>>>())).ReturnsAsync(true);

        _sut = new AdjustInventoryStockCommandHandler(
            _locationRepoMock.Object, _unitRepo, _reasonRepo, _balanceRepo, _logRepo,
            _dateTimeMock.Object, _userMock.Object, _unitOfWorkMock.Object);
    }

    // يفحص الرفض قبل فتح الترانزاكشن عند مستخدم غير صالح (401)، موقع معطل (400)، سبب غير مخصص للتسوية (400)، أو وحدة غير موجودة (404)
    [Fact]
    public async Task Handle_WhenPreconditionsFail_ShouldFailWithoutOpeningTransaction()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new AdjustInventoryStockCommand(1, 2, 1m, 6, "جرد"), CancellationToken.None)).StatusCode.Should().Be(401);
        _userMock.Setup(u => u.UserId).Returns(7);

        _locationRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Location, bool>>>())).ReturnsAsync(false);
        (await _sut.Handle(new AdjustInventoryStockCommand(1, 2, 1m, 6, "جرد"), CancellationToken.None)).StatusCode.Should().Be(400);
        _locationRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Location, bool>>>())).ReturnsAsync(true);

        _reasonRepo.SetData(new InventoryReason { ReasonTypeId = 6, IsActive = true, IsAdjustmentAllowed = false });
        (await _sut.Handle(new AdjustInventoryStockCommand(1, 2, 1m, 6, "جرد"), CancellationToken.None)).ErrorMessage.Should().Contain("للتسويات الجردية");
        _reasonRepo.SetData(new InventoryReason { ReasonTypeId = 6, IsActive = true, IsAdjustmentAllowed = true });

        _unitRepo.SetData();
        (await _sut.Handle(new AdjustInventoryStockCommand(1, 2, 1m, 6, "جرد"), CancellationToken.None)).StatusCode.Should().Be(404);

        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص التراجع والرفض برمز 400 إذا أدت التسوية السالبة إلى رصيد أقل من الصفر (حماية CK_InventoryBalances_NonNegative)
    [Fact]
    public async Task Handle_WhenNegativeAdjustmentResultsInNegativeStock_ShouldRollbackAndReturn400()
    {
        // الرصيد الحالي 10 حبات، والمطلوب خصم 2 كرتون × 6 = -12 -> يصبح -2 (ممنوع!)
        var balance = new InventoryBalance { LocationId = 1, ProductId = 50, Quantity = 10m };
        _balanceRepo.SetData(balance);

        var result = await _sut.Handle(new AdjustInventoryStockCommand(1, 2, -2m, 6, "تلف"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("12").And.Contain("10");
        balance.Quantity.Should().Be(10m); // لم يتأثر

        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص إنشاء سجل InventoryBalance جديد عند الزيادة الجردية لمنتج ليس له رصيد سابق في الموقع وتوثيق InventoryLog موجب
    [Fact]
    public async Task Handle_WhenPositiveAdjustmentWithNoExistingBalance_ShouldCreateNewBalanceAndLogAndCommit()
    {
        // 2 كرتون × 6 = +12 حبة
        var result = await _sut.Handle(new AdjustInventoryStockCommand(1, 2, 2m, 6, "  جرد افتتاحي  "), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        result.Data.Should().Be(12m);

        _balanceRepo.AddedItems.Should().ContainSingle();
        _balanceRepo.AddedItems[0].LocationId.Should().Be(1);
        _balanceRepo.AddedItems[0].ProductId.Should().Be(50);
        _balanceRepo.AddedItems[0].Quantity.Should().Be(12m);

        _logRepo.AddedItems.Should().ContainSingle();
        _logRepo.AddedItems[0].ChangeQuantity.Should().Be(12m);
        _logRepo.AddedItems[0].BalanceAfterChange.Should().Be(12m);
        _logRepo.AddedItems[0].Notes.Should().Be("جرد افتتاحي");
        _logRepo.AddedItems[0].ReasonTypeId.Should().Be(6);

        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص تسوية سالبة مسموحة تصل بالرصيد إلى الصفر تماماً (حد فاصل) وتحديث الرصيد وتوثيق حركة سالبة
    [Fact]
    public async Task Handle_WhenNegativeAdjustmentBringsStockToExactZero_ShouldSucceedAndUpdateBalance()
    {
        var balance = new InventoryBalance { LocationId = 1, ProductId = 50, Quantity = 12m };
        _balanceRepo.SetData(balance);

        var result = await _sut.Handle(new AdjustInventoryStockCommand(1, 2, -2m, 6, "إتلاف كامل الكمية"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().Be(0m);
        balance.Quantity.Should().Be(0m);
        _logRepo.AddedItems.Should().ContainSingle();
        _logRepo.AddedItems[0].ChangeQuantity.Should().Be(-12m);
        _logRepo.AddedItems[0].BalanceAfterChange.Should().Be(0m);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص عمل Rollback وإرجاع خطأ 500 عند حدوث استثناء مفاجئ أثناء الحفظ
    [Fact]
    public async Task Handle_WhenExceptionOccurs_ShouldRollbackAndReturn500()
    {
        _unitOfWorkMock.Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new Exception("DB Failure"));

        var result = await _sut.Handle(new AdjustInventoryStockCommand(1, 2, 1m, 6, "زيادة"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(500);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }
}