using System.Collections;
using System.Linq.Expressions;
using Application.Features.TransferOrders.Commands.CreateTransferOrder;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.TransferOrders.Commands.CreateTransferOrder;

public class CreateTransferOrderCommandHandlerTests
{
    private readonly Mock<ITransferOrderRepository> _transferRepoMock;
    private readonly Mock<ILocationRepository> _locationRepoMock;
    private readonly Mock<IGenericRepository<ProductUnit>> _unitRepoMock;
    private readonly Mock<IGenericRepository<ProductPriceHistory>> _priceHistoryRepoMock;
    private readonly Mock<IGenericRepository<InventoryBalance>> _inventoryBalanceRepoMock;
    private readonly Mock<IGenericRepository<InventoryLog>> _inventoryLogRepoMock;
    private readonly Mock<ISequenceGenerator> _sequenceGeneratorMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;

    private readonly CreateTransferOrderCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 26, 11, 0, 0);
    private const int DefaultUserId = 7;
    private const int FromLocId = 1;
    private const int ToLocId = 2;

    public CreateTransferOrderCommandHandlerTests()
    {
        _transferRepoMock = new Mock<ITransferOrderRepository>();
        _locationRepoMock = new Mock<ILocationRepository>();
        _unitRepoMock = new Mock<IGenericRepository<ProductUnit>>();
        _priceHistoryRepoMock = new Mock<IGenericRepository<ProductPriceHistory>>();
        _inventoryBalanceRepoMock = new Mock<IGenericRepository<InventoryBalance>>();
        _inventoryLogRepoMock = new Mock<IGenericRepository<InventoryLog>>();
        _sequenceGeneratorMock = new Mock<ISequenceGenerator>();
        _userMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        // التجهيز الافتراضي للمسار السعيد
        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);

        SetupExistingTransferNumber(null);
        SetupLocations(
            new Location { LocationId = FromLocId, LocationName = "المخزن الرئيسي", IsActive = true },
            new Location { LocationId = ToLocId, LocationName = "صالة العرض", IsActive = true });

        SetupUnits(
            CreateUnit(unitId: 1, productId: 10, unitName: "حبة", piecesPerUnit: 1m),
            CreateUnit(unitId: 2, productId: 10, unitName: "كرتون", piecesPerUnit: 6m));

        SetupPriceHistories(
            new ProductPriceHistory
            {
                UnitId = 2,
                EffectiveCost = 3_000m,
                IsCurrent = true,
                IsActive = true,
                Unit = new ProductUnit { UnitId = 2, ProductId = 10, PiecesPerUnit = 6m }
            });

        SetupInventoryBalances(
            new InventoryBalance { LocationId = FromLocId, ProductId = 10, Quantity = 30m },
            new InventoryBalance { LocationId = ToLocId, ProductId = 10, Quantity = 5m });

        SetupTransferSequence("TRF-0000001");

        _sut = new CreateTransferOrderCommandHandler(
            _transferRepoMock.Object,
            _locationRepoMock.Object,
            _unitRepoMock.Object,
            _priceHistoryRepoMock.Object,
            _inventoryBalanceRepoMock.Object,
            _inventoryLogRepoMock.Object,
            _sequenceGeneratorMock.Object,
            _userMock.Object,
            _unitOfWorkMock.Object,
            _dateTimeMock.Object);
    }

    #region 1. الحماية الأولية، Idempotency، الموقعان، والوحدات

    // يفحص رفض التحويل برمز 401 إذا كان معرف المستخدم صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401Failure(int userId)
    {
        // Arrange
        _userMock.Setup(u => u.UserId).Returns(userId);

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(401);
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص إرجاع رقم إذن التحويل السابق بنجاح وملاحظة عند تكرار IdempotencyKey دون فتح Transaction
    [Fact]
    public async Task Handle_WhenIdempotencyKeyAlreadyExists_ShouldReturnSuccessWithNoteWithoutOpeningTransaction()
    {
        // Arrange
        SetupExistingTransferNumber("TRF-0000777");

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data.Should().Be("TRF-0000777");
        result.WasAlreadyInRequestedState.Should().BeTrue();
        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص منع التحويل من موقع إلى نفس الموقع داخل الهاندلر
    [Fact]
    public async Task Handle_WhenFromAndToLocationsAreIdentical_ShouldReturn400Failure()
    {
        // Arrange
        var command = CreateValidCommand() with { FromLocationId = 1, ToLocationId = 1 };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("نفس الموقع");
    }

    // يفحص رفض التحويل إذا كان الموقع المرسل أو الموقع المستلم غير موجود أو معطلاً
    [Theory]
    [InlineData(false, true, "الموقع المرسِل")]
    [InlineData(true, false, "الموقع المستلِم")]
    public async Task Handle_WhenFromOrToLocationIsInactive_ShouldReturn400Failure(
        bool isFromActive, bool isToActive, string expectedError)
    {
        // Arrange
        SetupLocations(
            new Location { LocationId = FromLocId, LocationName = "المخزن", IsActive = isFromActive },
            new Location { LocationId = ToLocId, LocationName = "المعرض", IsActive = isToActive });

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain(expectedError);
    }

    // يفحص إرجاع 404 إذا كانت إحدى الوحدات المطلوبة غير موجودة، و400 إذا كانت الوحدة أو المنتج الأب معطلاً
    [Fact]
    public async Task Handle_WhenRequestedUnitNotFoundOrInactive_ShouldReturnFailureWithoutOpeningTransaction()
    {
        // Arrange 1: وحدة غير موجودة
        var missingUnitCmd = CreateValidCommand() with { Items = new[] { new CreateTransferOrderItemCommand(999, 1m) } };
        var notFoundRes = await _sut.Handle(missingUnitCmd, CancellationToken.None);
        notFoundRes.IsSuccess.Should().BeFalse();
        notFoundRes.StatusCode.Should().Be(404);

        // Arrange 2: وحدة معطلة
        SetupUnits(CreateUnit(unitId: 2, productId: 10, unitName: "كرتون", piecesPerUnit: 6m, isActive: false));
        var inactiveRes = await _sut.Handle(CreateValidCommand(), CancellationToken.None);
        inactiveRes.IsSuccess.Should().BeFalse();
        inactiveRes.StatusCode.Should().Be(400);
        inactiveRes.ErrorMessage.Should().Contain("معطّل حالياً");

        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص التراجع والرفض عند نقص الرصيد في الموقع المرسل (حتى لو تم توزيع نفس المنتج على وحدتين: كرتون + حبات)
    [Fact]
    public async Task Handle_WhenCombinedBaseQtyForSameProductExceedsFromLocationStock_ShouldRollbackWithoutDeduction()
    {
        // Arrange: المتاح 14 حبة. المطلوب: 2 كرتون (12) + 3 حبات (3) = 15 > 14
        var fromBal = new InventoryBalance { LocationId = FromLocId, ProductId = 10, Quantity = 14m };
        SetupInventoryBalances(fromBal);

        var command = CreateValidCommand() with
        {
            Items = new[]
            {
                new CreateTransferOrderItemCommand(UnitId: 2, Quantity: 2m), // 12 حبة
                new CreateTransferOrderItemCommand(UnitId: 1, Quantity: 3m)  // 3 حبات
            }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("14").And.Contain("15");
        fromBal.Quantity.Should().Be(14m); // لم يتأثر الرصيد

        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    #endregion

    #region 2. المسارات السعيدة، لقطة التكلفة، الأرصدة الجديدة، ومعالجة التزامن

    // يفحص المسار السعيد: خصم من المرسل وإضافة للمستلم وتوثيق سجلي TransferOut و TransferIn وحفظ لقطة التكلفة المباشرة واعتماد Commit برمز 201
    [Fact]
    public async Task Handle_WhenValidTransferWithDirectUnitCost_ShouldUpdateBothBalancesLogOutAndInAndCommit201()
    {
        // Arrange: 2 كرتون × 6 = 12 حبة -> المرسل: 30 -> 18، المستلم: 5 -> 17، التكلفة المباشرة للكرتون = 3,000
        var fromBal = new InventoryBalance { LocationId = FromLocId, ProductId = 10, Quantity = 30m };
        var toBal = new InventoryBalance { LocationId = ToLocId, ProductId = 10, Quantity = 5m };
        SetupInventoryBalances(fromBal, toBal);

        TransferOrder? savedTransfer = null;
        _transferRepoMock
            .Setup(r => r.AddAsync(It.IsAny<TransferOrder>()))
            .Callback<TransferOrder>(t => savedTransfer = t)
            .ReturnsAsync((TransferOrder t) => t);

        var addedLogs = CaptureAddedLogs();

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert: النتيجة
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be("TRF-0000001");

        // Assert: الأرصدة
        fromBal.Quantity.Should().Be(18m);
        toBal.Quantity.Should().Be(17m);

        // Assert: تفاصيل إذن التحويل ولقطة التكلفة
        savedTransfer.Should().NotBeNull();
        savedTransfer!.TransferDetails.Should().ContainSingle();
        var detail = savedTransfer.TransferDetails.First();
        detail.Quantity.Should().Be(2m);
        detail.PiecesPerUnitSnapshot.Should().Be(6m);
        detail.UnitCostSnapshot.Should().Be(3_000m);

        // Assert: سجلان في InventoryLogs (خروج سالب + دخول موجب)
        addedLogs.Should().HaveCount(2);

        addedLogs[0].LocationId.Should().Be(FromLocId);
        addedLogs[0].ChangeQuantity.Should().Be(-12m);
        addedLogs[0].BalanceAfterChange.Should().Be(18m);
        addedLogs[0].ReasonTypeId.Should().Be(InventoryReasonConsts.TransferOut);

        addedLogs[1].LocationId.Should().Be(ToLocId);
        addedLogs[1].ChangeQuantity.Should().Be(12m);
        addedLogs[1].BalanceAfterChange.Should().Be(17m);
        addedLogs[1].ReasonTypeId.Should().Be(InventoryReasonConsts.TransferIn);

        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص حساب لقطة التكلفة تلقائياً بضرب تكلفة الحبة الأساسية × معامل التحويل عند عدم وجود تكلفة مباشرة للكرتون، وإنشاء رصيد جديد للموقع المستلم
    [Fact]
    public async Task Handle_WhenNoDirectUnitCostAndNoBalanceInToLocation_ShouldFallbackToBaseCostAndCreateToLocationBalance()
    {
        // Arrange:
        // الكرتون (UnitId = 2, PiecesPerUnit = 6) ليس له تكلفة مباشرة، بينما الحبة (UnitId = 1) تكلفتها 250 -> 250 × 6 = 1,500
        // والموقع المستلم (ToLocId = 2) ليس فيه رصيد سابق للمنتج 10
        SetupPriceHistories(
            new ProductPriceHistory
            {
                UnitId = 1,
                EffectiveCost = 250m,
                IsCurrent = true,
                IsActive = true,
                Unit = new ProductUnit { UnitId = 1, ProductId = 10, PiecesPerUnit = 1m }
            });

        SetupInventoryBalances(new InventoryBalance { LocationId = FromLocId, ProductId = 10, Quantity = 30m });

        TransferOrder? savedTransfer = null;
        _transferRepoMock
            .Setup(r => r.AddAsync(It.IsAny<TransferOrder>()))
            .Callback<TransferOrder>(t => savedTransfer = t)
            .ReturnsAsync((TransferOrder t) => t);

        var addedBalances = new List<InventoryBalance>();
        _inventoryBalanceRepoMock
            .Setup(r => r.AddAsync(It.IsAny<InventoryBalance>()))
            .Callback<InventoryBalance>(b => addedBalances.Add(b))
            .ReturnsAsync((InventoryBalance b) => b);

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        savedTransfer!.TransferDetails.First().UnitCostSnapshot.Should().Be(1_500m); // 250 × 6

        addedBalances.Should().ContainSingle();
        addedBalances[0].LocationId.Should().Be(ToLocId);
        addedBalances[0].ProductId.Should().Be(10);
        addedBalances[0].Quantity.Should().Be(12m);
    }

    // يفحص تحويل نفس المنتج بوحدتين مختلفتين (كرتون + حبات) بتتبع الأرصدة المتتابعة بدقة في كلا الموقعين
    [Fact]
    public async Task Handle_WhenTransferringSameProductInTwoDifferentUnits_ShouldTrackRunningBalancesInBothLocations()
    {
        // Arrange: المرسل 20، المستلم 0 -> السطر1: 2 كرتون (12) -> المرسل 8، المستلم 12 -> السطر2: 2 حبة (2) -> المرسل 6، المستلم 14
        var fromBal = new InventoryBalance { LocationId = FromLocId, ProductId = 10, Quantity = 20m };
        SetupInventoryBalances(fromBal);
        var addedLogs = CaptureAddedLogs();

        var command = CreateValidCommand() with
        {
            Items = new[]
            {
                new CreateTransferOrderItemCommand(UnitId: 2, Quantity: 2m), // 12 حبة
                new CreateTransferOrderItemCommand(UnitId: 1, Quantity: 2m)  // 2 حبة
            }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        fromBal.Quantity.Should().Be(6m);
        addedLogs.Should().HaveCount(4);
        addedLogs[0].BalanceAfterChange.Should().Be(8m);  // المرسل بعد السطر 1
        addedLogs[1].BalanceAfterChange.Should().Be(12m); // المستلم بعد السطر 1
        addedLogs[2].BalanceAfterChange.Should().Be(6m);  // المرسل بعد السطر 2
        addedLogs[3].BalanceAfterChange.Should().Be(14m); // المستلم بعد السطر 2
    }

    // يفحص عمل Rollback وإرجاع 500 عند حدوث استثناء مفاجئ أثناء الحفظ دون وجود إذن متزامن
    [Fact]
    public async Task Handle_WhenUnexpectedExceptionOccurs_ShouldRollbackAndReturn500()
    {
        // Arrange
        _unitOfWorkMock
            .Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("SQL Timeout"));

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(500);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    // يفحص التعافي من سباق التزامن (Concurrency): عند حدوث استثناء ووجود إذن تحويل محفوظ بنفس IdempotencyKey يرجع رقمه بنجاح وملاحظة
    [Fact]
    public async Task Handle_WhenConcurrentIdempotencyRaceOccurs_ShouldRollbackAndReturnExistingTransferNumberWithNote()
    {
        // Arrange
        _transferRepoMock
            .SetupSequence(r => r.GetAsync(
                It.IsAny<Expression<Func<TransferOrder, bool>>>(),
                It.IsAny<Expression<Func<TransferOrder, string>>>()))
            .ReturnsAsync((string?)null)
            .ReturnsAsync("TRF-0000999");

        _unitOfWorkMock
            .Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("UNIQUE KEY violation"));

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data.Should().Be("TRF-0000999");
        result.WasAlreadyInRequestedState.Should().BeTrue();
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    #endregion

    #region Helpers & Builders

    private void SetupExistingTransferNumber(string? transferNo) =>
        _transferRepoMock
            .Setup(r => r.GetAsync(
                It.IsAny<Expression<Func<TransferOrder, bool>>>(),
                It.IsAny<Expression<Func<TransferOrder, string>>>()))
            .ReturnsAsync(transferNo);

    private void SetupLocations(params Location[] locations) => SetupProjectedGetAll(_locationRepoMock, locations);
    private void SetupUnits(params ProductUnit[] units) => SetupProjectedGetAll(_unitRepoMock, units);
    private void SetupPriceHistories(params ProductPriceHistory[] prices) => SetupProjectedGetAll(_priceHistoryRepoMock, prices);

    private void SetupInventoryBalances(params InventoryBalance[] balances) =>
        _inventoryBalanceRepoMock
            .Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<InventoryBalance, bool>>>()))
            .ReturnsAsync((Expression<Func<InventoryBalance, bool>> pred) => balances.Where(pred.Compile()).ToList());

    private void SetupTransferSequence(string transferNo) =>
        _sequenceGeneratorMock
            .Setup(s => s.GetNextTransferNumberAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(transferNo);

    private List<InventoryLog> CaptureAddedLogs()
    {
        var list = new List<InventoryLog>();
        _inventoryLogRepoMock
            .Setup(r => r.AddAsync(It.IsAny<InventoryLog>()))
            .Callback<InventoryLog>(l => list.Add(l))
            .ReturnsAsync((InventoryLog l) => l);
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

    private static ProductUnit CreateUnit(
        int unitId, int productId, string unitName, decimal piecesPerUnit, bool isActive = true, bool isProductActive = true) =>
        new()
        {
            UnitId = unitId,
            ProductId = productId,
            UnitName = unitName,
            PiecesPerUnit = piecesPerUnit,
            IsActive = isActive,
            Product = new Product { Name = "منتج تحويل", IsActive = isProductActive }
        };

    private static CreateTransferOrderCommand CreateValidCommand() =>
        new(
            IdempotencyKey: Guid.NewGuid(),
            FromLocationId: FromLocId,
            ToLocationId: ToLocId,
            Notes: "تحويل للمعرض",
            Items: new[] { new CreateTransferOrderItemCommand(UnitId: 2, Quantity: 2m) });

    #endregion
}