using System.Collections;
using System.Linq.Expressions;
using Application.Features.TransferOrders.Commands.CancelTransferOrder;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.TransferOrders.Commands.CancelTransferOrder;

public class CancelTransferOrderCommandHandlerTests
{
    private readonly Mock<ITransferOrderRepository> _transferRepoMock;
    private readonly Mock<IGenericRepository<TransferDetail>> _transferDetailRepoMock;
    private readonly Mock<ILocationRepository> _locationRepoMock;
    private readonly Mock<IGenericRepository<ProductUnit>> _unitRepoMock;
    private readonly Mock<IGenericRepository<InventoryBalance>> _inventoryBalanceRepoMock;
    private readonly Mock<IGenericRepository<InventoryLog>> _inventoryLogRepoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;

    private readonly CancelTransferOrderCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 26, 12, 30, 0);
    private const int DefaultUserId = 7;
    private const int DefaultTransferId = 400;
    private const int FromLocId = 1;
    private const int ToLocId = 2;

    public CancelTransferOrderCommandHandlerTests()
    {
        _transferRepoMock = new Mock<ITransferOrderRepository>();
        _transferDetailRepoMock = new Mock<IGenericRepository<TransferDetail>>();
        _locationRepoMock = new Mock<ILocationRepository>();
        _unitRepoMock = new Mock<IGenericRepository<ProductUnit>>();
        _inventoryBalanceRepoMock = new Mock<IGenericRepository<InventoryBalance>>();
        _inventoryLogRepoMock = new Mock<IGenericRepository<InventoryLog>>();
        _userMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);

        SetupTransferOrder(CreateActiveTransfer());
        SetupLocations(
            new Location { LocationId = FromLocId, LocationName = "المخزن", IsActive = true },
            new Location { LocationId = ToLocId, LocationName = "المعرض", IsActive = true });
        SetupTransferDetails(CreateDetail(unitId: 2, qty: 2m, piecesPerUnit: 6m)); // 12 حبة
        SetupUnits(new ProductUnit { UnitId = 2, ProductId = 10, Product = new Product { Name = "منتج تحويل" } });
        SetupInventoryBalances(
            new InventoryBalance { LocationId = FromLocId, ProductId = 10, Quantity = 18m },
            new InventoryBalance { LocationId = ToLocId, ProductId = 10, Quantity = 17m });

        _sut = new CancelTransferOrderCommandHandler(
            _transferRepoMock.Object,
            _transferDetailRepoMock.Object,
            _locationRepoMock.Object,
            _unitRepoMock.Object,
            _inventoryBalanceRepoMock.Object,
            _inventoryLogRepoMock.Object,
            _userMock.Object,
            _unitOfWorkMock.Object,
            _dateTimeMock.Object);
    }

    #region 1. حالات الرفض وشروط الحماية

    // يفحص رفض الإلغاء برمز 401 إذا كان معرف المستخدم صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401Failure(int userId)
    {
        // Arrange
        _userMock.Setup(u => u.UserId).Returns(userId);

        // Act
        var result = await _sut.Handle(new CancelTransferOrderCommand(DefaultTransferId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(401);
    }

    // يفحص إرجاع 404 إذا لم يوجد إذن التحويل، و409 إذا كان ملغى مسبقاً
    [Fact]
    public async Task Handle_WhenTransferNotFoundOrAlreadyCancelled_ShouldReturn404Or409()
    {
        // Not Found
        SetupTransferOrder(null);
        var notFound = await _sut.Handle(new CancelTransferOrderCommand(DefaultTransferId), CancellationToken.None);
        notFound.IsSuccess.Should().BeFalse();
        notFound.StatusCode.Should().Be(404);

        // Already Cancelled
        SetupTransferOrder(CreateActiveTransfer(isActive: false));
        var conflict = await _sut.Handle(new CancelTransferOrderCommand(DefaultTransferId), CancellationToken.None);
        conflict.IsSuccess.Should().BeFalse();
        conflict.StatusCode.Should().Be(409);
    }

    // يفحص منع الإلغاء برمز 400 إذا كان أحد الموقعين (المرسل أو المستلم) معطّلاً حالياً
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Handle_WhenEitherLocationIsInactive_ShouldReturn400Failure(bool isFromActive, bool isToActive)
    {
        // Arrange
        SetupLocations(
            new Location { LocationId = FromLocId, LocationName = "المخزن", IsActive = isFromActive },
            new Location { LocationId = ToLocId, LocationName = "المعرض", IsActive = isToActive });

        // Act
        var result = await _sut.Handle(new CancelTransferOrderCommand(DefaultTransferId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("أحد الموقعين");
    }

    // يفحص رفض الإلغاء إذا لم توجد تفاصيل فعالة (400) أو فُقدت إحدى الوحدات في جدول الوحدات (409) قبل فتح الترانزاكشن
    [Fact]
    public async Task Handle_WhenNoDetailsOrUnitMappingMissing_ShouldFailWithoutOpeningTransaction()
    {
        // No details
        SetupTransferDetails();
        var noDetails = await _sut.Handle(new CancelTransferOrderCommand(DefaultTransferId), CancellationToken.None);
        noDetails.StatusCode.Should().Be(400);

        // Missing unit mapping
        SetupTransferDetails(CreateDetail(unitId: 2, qty: 2m, piecesPerUnit: 6m));
        SetupUnits();
        var missingUnits = await _sut.Handle(new CancelTransferOrderCommand(DefaultTransferId), CancellationToken.None);
        missingUnits.StatusCode.Should().Be(409);

        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص التراجع والرفض برمز 409 إذا كان الموقع المستلم (ToLocation) قد باع جزءاً من البضاعة ولم يعد رصيده يكفي لعكس التحويل
    [Fact]
    public async Task Handle_WhenToLocationStockIsInsufficientToReverse_ShouldRollbackAndReturn409()
    {
        // Arrange: المطلوب عكسه 12 حبة، المتاح في المعرض (ToLocation) هو 5 حبات فقط
        var toBal = new InventoryBalance { LocationId = ToLocId, ProductId = 10, Quantity = 5m };
        SetupInventoryBalances(
            new InventoryBalance { LocationId = FromLocId, ProductId = 10, Quantity = 18m },
            toBal);

        // Act
        var result = await _sut.Handle(new CancelTransferOrderCommand(DefaultTransferId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("5").And.Contain("12");
        toBal.Quantity.Should().Be(5m); // لم يتأثر الرصيد

        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    #endregion

    #region 2. المسار السعيد، الحالات الحدية، ومعالجة الاستثناءات

    // يفحص المسار السعيد الكامل: خصم من الموقع المستلم وإعادة للموقع المرسل وتوثيق سجلي TransferOut و TransferIn وتعطيل التفاصيل ورأس الإذن ودمج السبب
    [Fact]
    public async Task Handle_WhenValidTransferCancelled_ShouldReverseBothBalancesLogOutAndInDeactivateAndCommit()
    {
        // Arrange: المستلم 17 -> -12 = 5، المرسل 18 -> +12 = 30
        var transfer = CreateActiveTransfer(notes: "تحويل صباحي");
        var detail = CreateDetail(unitId: 2, qty: 2m, piecesPerUnit: 6m);
        var fromBal = new InventoryBalance { LocationId = FromLocId, ProductId = 10, Quantity = 18m };
        var toBal = new InventoryBalance { LocationId = ToLocId, ProductId = 10, Quantity = 17m };

        SetupTransferOrder(transfer);
        SetupTransferDetails(detail);
        SetupInventoryBalances(fromBal, toBal);

        var addedLogs = CaptureAddedLogs();

        // Act
        var result = await _sut.Handle(new CancelTransferOrderCommand(DefaultTransferId, Reason: "  تحويل لفرع خاطئ  "), CancellationToken.None);

        // Assert: النتيجة والأرصدة
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        toBal.Quantity.Should().Be(5m);
        fromBal.Quantity.Should().Be(30m);

        // Assert: سجلان عكسيان في InventoryLogs
        addedLogs.Should().HaveCount(2);
        addedLogs[0].LocationId.Should().Be(ToLocId);
        addedLogs[0].ChangeQuantity.Should().Be(-12m);
        addedLogs[0].BalanceAfterChange.Should().Be(5m);
        addedLogs[0].ReasonTypeId.Should().Be(InventoryReasonConsts.TransferOut);

        addedLogs[1].LocationId.Should().Be(FromLocId);
        addedLogs[1].ChangeQuantity.Should().Be(12m);
        addedLogs[1].BalanceAfterChange.Should().Be(30m);
        addedLogs[1].ReasonTypeId.Should().Be(InventoryReasonConsts.TransferIn);

        // Assert: التعطيل المنطقي والملاحظات
        detail.IsActive.Should().BeFalse();
        detail.DeactivatedByUserId.Should().Be(DefaultUserId);

        transfer.IsActive.Should().BeFalse();
        transfer.DeactivatedByUserId.Should().Be(DefaultUserId);
        transfer.DeactivatedDate.Should().Be(_fixedNow);
        transfer.Notes.Should().Be("تحويل صباحي | [إلغاء التحويل]: تحويل لفرع خاطئ");

        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص إنشاء سجل InventoryBalance جديد في الموقع المرسِل (FromLocation) عند عكس التحويل إذا لم يعد له سجل رصيد هناك
    [Fact]
    public async Task Handle_WhenFromLocationHasNoBalanceRecord_ShouldCreateNewBalanceForFromLocation()
    {
        // Arrange: يوجد رصيد في المستلم فقط (ToLocation) ولا يوجد سجل في المرسل
        SetupInventoryBalances(new InventoryBalance { LocationId = ToLocId, ProductId = 10, Quantity = 17m });
        var addedBalances = new List<InventoryBalance>();
        _inventoryBalanceRepoMock
            .Setup(r => r.AddAsync(It.IsAny<InventoryBalance>()))
            .Callback<InventoryBalance>(b => addedBalances.Add(b))
            .ReturnsAsync((InventoryBalance b) => b);

        // Act
        var result = await _sut.Handle(new CancelTransferOrderCommand(DefaultTransferId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        addedBalances.Should().ContainSingle();
        addedBalances[0].LocationId.Should().Be(FromLocId);
        addedBalances[0].ProductId.Should().Be(10);
        addedBalances[0].Quantity.Should().Be(12m);
    }

    // يفحص حماية الملاحظات من تجاوز 1000 حرف عند دمج ملاحظة قديمة طويلة مع سبب إلغاء طويل
    [Fact]
    public async Task Handle_WhenCombinedNotesExceed1000Chars_ShouldSafelyTruncateTo1000Chars()
    {
        // Arrange
        var transfer = CreateActiveTransfer(notes: new string('ن', 800));
        SetupTransferOrder(transfer);

        // Act
        var result = await _sut.Handle(new CancelTransferOrderCommand(DefaultTransferId, Reason: new string('س', 400)), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        transfer.Notes!.Length.Should().Be(1000);
    }

    // يفحص التراجع وإرجاع خطأ 500 عند حدوث استثناء مفاجئ أثناء الترانزاكشن
    [Fact]
    public async Task Handle_WhenExceptionOccursInsideTransaction_ShouldRollbackAndReturn500()
    {
        // Arrange
        _unitOfWorkMock
            .Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("SQL Timeout"));

        // Act
        var result = await _sut.Handle(new CancelTransferOrderCommand(DefaultTransferId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(500);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    #endregion

    #region Helpers & Builders

    private void SetupTransferOrder(TransferOrder? order) => _transferRepoMock.Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<TransferOrder, bool>>>())).ReturnsAsync(order);
    private void SetupTransferDetails(params TransferDetail[] details) => _transferDetailRepoMock.Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<TransferDetail, bool>>>())).ReturnsAsync(details.ToList());
    private void SetupLocations(params Location[] locations) => SetupProjectedGetAll(_locationRepoMock, locations);
    private void SetupUnits(params ProductUnit[] units) => SetupProjectedGetAll(_unitRepoMock, units);
    private void SetupInventoryBalances(params InventoryBalance[] balances) => _inventoryBalanceRepoMock.Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<InventoryBalance, bool>>>())).ReturnsAsync(balances.ToList());

    private List<InventoryLog> CaptureAddedLogs()
    {
        var list = new List<InventoryLog>();
        _inventoryLogRepoMock.Setup(r => r.AddAsync(It.IsAny<InventoryLog>())).Callback<InventoryLog>(l => list.Add(l)).ReturnsAsync((InventoryLog l) => l);
        return list;
    }

    private static void SetupProjectedGetAll<TRepo, TEntity>(Mock<TRepo> repoMock, IEnumerable<TEntity> source)
        where TRepo : class, IGenericRepository<TEntity>
        where TEntity : class
    {
        repoMock
            .Setup(r => r.GetAllAsync(
                It.IsAny<Expression<Func<TEntity, It.IsAnyType>>>(),
                It.IsAny<Expression<Func<TEntity, bool>>?>(),
                It.IsAny<Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>>?>()))
            .Returns(new InvocationFunc(invocation =>
            {
                var selector = ((LambdaExpression)invocation.Arguments[0]).Compile();
                var predicateExpr = invocation.Arguments[1] as Expression<Func<TEntity, bool>>;
                var filtered = predicateExpr is null ? source : source.Where(predicateExpr.Compile());

                var resultType = invocation.Method.GetGenericArguments()[0];
                var listType = typeof(List<>).MakeGenericType(resultType);
                var list = (IList)Activator.CreateInstance(listType)!;

                foreach (var item in filtered)
                    list.Add(selector.DynamicInvoke(item));

                var readOnlyListType = typeof(IReadOnlyList<>).MakeGenericType(resultType);
                var fromResult = typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(readOnlyListType);
                return fromResult.Invoke(null, new object[] { list })!;
            }));
    }

    private static TransferOrder CreateActiveTransfer(bool isActive = true, string? notes = null) =>
        new()
        {
            TransferId = DefaultTransferId,
            TransferNumber = "TRF-0000400",
            FromLocationId = FromLocId,
            ToLocationId = ToLocId,
            IsActive = isActive,
            Notes = notes
        };

    private static TransferDetail CreateDetail(int unitId, decimal qty, decimal piecesPerUnit) =>
        new()
        {
            TransferId = DefaultTransferId,
            UnitId = unitId,
            Quantity = qty,
            PiecesPerUnitSnapshot = piecesPerUnit,
            IsActive = true
        };

    #endregion
}