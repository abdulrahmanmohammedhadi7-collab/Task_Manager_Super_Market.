using System.Collections;
using System.Linq.Expressions;
using Application.Features.Periods.Commands.ClosePeriod;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Periods.Commands.ClosePeriod;

public class ClosePeriodCommandHandlerTests
{
    private readonly Mock<IPeriodRepository> _periodRepoMock;
    private readonly Mock<IGenericRepository<CashTransaction>> _cashRepoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;

    private readonly ClosePeriodCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 26, 22, 0, 0);
    private const int DefaultUserId = 7;
    private const int DefaultPeriodId = 5;

    public ClosePeriodCommandHandlerTests()
    {
        _periodRepoMock = new Mock<IPeriodRepository>();
        _cashRepoMock = new Mock<IGenericRepository<CashTransaction>>();
        _userMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);

        SetupPeriod(CreateOpenPeriod(openingCash: 5_000m));
        SetupCashMovements(); // بدون حركات افتراضياً

        _sut = new ClosePeriodCommandHandler(
            _periodRepoMock.Object,
            _cashRepoMock.Object,
            _userMock.Object,
            _unitOfWorkMock.Object,
            _dateTimeMock.Object);
    }

    #region 1. حالات الرفض الأولية

    // يفحص رفض إغلاق الوردية برمز 401 إذا كان معرف المستخدم صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401Failure(int userId)
    {
        // Arrange
        _userMock.Setup(u => u.UserId).Returns(userId);

        // Act
        var result = await _sut.Handle(new ClosePeriodCommand(DefaultPeriodId, 5_000m, null), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(401);
    }

    // يفحص رفض إغلاق الوردية برمز 400 إذا كان المبلغ الفعلي المعدود سالباً
    [Fact]
    public async Task Handle_WhenActualCashIsNegative_ShouldReturn400Failure()
    {
        // Act
        var result = await _sut.Handle(new ClosePeriodCommand(DefaultPeriodId, -100m, null), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
    }

    // يفحص إرجاع 404 إذا كانت الوردية غير موجودة أو معطلة
    [Fact]
    public async Task Handle_WhenPeriodNotFound_ShouldReturn404Failure()
    {
        // Arrange
        SetupPeriod(null);

        // Act
        var result = await _sut.Handle(new ClosePeriodCommand(DefaultPeriodId, 5_000m, null), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(404);
    }

    // يفحص إرجاع 409 إذا كانت الوردية مغلقة مسبقاً
    [Fact]
    public async Task Handle_WhenPeriodIsAlreadyClosed_ShouldReturn409Failure()
    {
        // Arrange
        SetupPeriod(CreateOpenPeriod(isClosed: true));

        // Act
        var result = await _sut.Handle(new ClosePeriodCommand(DefaultPeriodId, 5_000m, null), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("مغلقة مسبقاً");
    }

    #endregion

    #region 2. معادلة الجرد باليمني (مطابق، زيادة، عجز) وحماية التوقيت والاستثناء

    // يفحص جرداً مطابقاً تماماً (Difference == 0): احتساب حركات الصندوق الرئيسي النشطة لهذه الوردية فقط (تجاهل البنوك والملغاة والورديات الأخرى) وعدم إنشاء سند تسوية
    [Fact]
    public async Task Handle_WhenActualMatchesExpectedCash_ShouldClosePeriodWithoutAdjustmentAndIgnoreNonDrawerMovements()
    {
        // Arrange:
        // افتتاحي = 5,000 + مبيعات (+15,000) - باقي (-2,000) - مرتجع (-3,000) = المتوقع 15,000
        // حركات يجب تجاهلها بالفلتر: تحويل بنكي (AccountId = 4)، حركة ملغاة (IsActive = false)، وحركة لوردية أخرى (PeriodId = 99)
        var period = CreateOpenPeriod(openingCash: 5_000m);
        SetupPeriod(period);
        SetupCashMovements(
            new CashTransaction { PeriodId = DefaultPeriodId, AccountId = SystemAccountConsts.MainCashAccountId, IsActive = true, IsIncome = true, AmountYer = 15_000m },
            new CashTransaction { PeriodId = DefaultPeriodId, AccountId = SystemAccountConsts.MainCashAccountId, IsActive = true, IsIncome = false, AmountYer = 2_000m },
            new CashTransaction { PeriodId = DefaultPeriodId, AccountId = SystemAccountConsts.MainCashAccountId, IsActive = true, IsIncome = false, AmountYer = 3_000m },
            new CashTransaction { PeriodId = DefaultPeriodId, AccountId = 4, IsActive = true, IsIncome = true, AmountYer = 50_000m },       // بنك - يُتجاهل
            new CashTransaction { PeriodId = DefaultPeriodId, AccountId = SystemAccountConsts.MainCashAccountId, IsActive = false, IsIncome = true, AmountYer = 99_000m }, // ملغاة - تُتجاهل
            new CashTransaction { PeriodId = 99, AccountId = SystemAccountConsts.MainCashAccountId, IsActive = true, IsIncome = true, AmountYer = 88_000m }); // وردية أخرى - تُتجاهل

        // Act
        var result = await _sut.Handle(new ClosePeriodCommand(DefaultPeriodId, ActualCashYER: 15_000m, ClosingNotes: "  جرد مطابق  "), CancellationToken.None);

        // Assert: النتيجة
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        result.Data!.OpeningCashYER.Should().Be(5_000m);
        result.Data.ExpectedCashYER.Should().Be(15_000m);
        result.Data.ActualCashYER.Should().Be(15_000m);
        result.Data.DifferenceYER.Should().Be(0m);
        result.Data.AdjustmentTransactionId.Should().BeNull();

        // Assert: تحديث كيان الوردية
        period.IsClosed.Should().BeTrue();
        period.ClosedAt.Should().Be(_fixedNow);
        period.ClosedByUserId.Should().Be(DefaultUserId);
        period.ExpectedCashYer.Should().Be(15_000m);
        period.ActualCashYer.Should().Be(15_000m);
        period.ClosingNotes.Should().Be("جرد مطابق");

        // Assert: لم يُضف أي سند تسوية
        _cashRepoMock.Verify(r => r.AddAsync(It.IsAny<CashTransaction>()), Times.Never);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص حالة وجود زيادة في الدرج (Actual > Expected): إنشاء سند تسوية قبض (In, IsIncome = true) بقيمة الفرق وتوثيق كلمة "زيادة"
    [Fact]
    public async Task Handle_WhenCashOverageExists_ShouldCreateAdjustmentInTransaction()
    {
        // Arrange: المتوقع = 5,000، الفعلي = 5,500 -> زيادة +500
        CashTransaction? addedAdjustment = null;
        _cashRepoMock
            .Setup(r => r.AddAsync(It.IsAny<CashTransaction>()))
            .Callback<CashTransaction>(ct =>
            {
                ct.TransactionId = 901;
                addedAdjustment = ct;
            })
            .ReturnsAsync((CashTransaction ct) => ct);

        // Act
        var result = await _sut.Handle(new ClosePeriodCommand(DefaultPeriodId, ActualCashYER: 5_500m, ClosingNotes: null), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data!.DifferenceYER.Should().Be(500m);
        result.Data.AdjustmentTransactionId.Should().Be(901);

        addedAdjustment.Should().NotBeNull();
        addedAdjustment!.TransactionType.Should().Be(TransactionTypes.Adjustment);
        addedAdjustment.CashFlowDirection.Should().Be(CashFlowDirections.In);
        addedAdjustment.IsIncome.Should().BeTrue();
        addedAdjustment.CurrencyId.Should().Be(CurrencyConsts.YER);
        addedAdjustment.MethodId.Should().Be(PaymentMethodConsts.Cash);
        addedAdjustment.AccountId.Should().Be(SystemAccountConsts.MainCashAccountId);
        addedAdjustment.OriginalAmount.Should().Be(500m);
        addedAdjustment.AmountYer.Should().Be(500m);
        addedAdjustment.Notes.Should().Contain("زيادة");
    }

    // يفحص حالة وجود عجز في الدرج (Actual < Expected): إنشاء سند تسوية صرف (Out, IsIncome = false) بقيمة الفرق الموجبة وتوثيق كلمة "عجز"
    [Fact]
    public async Task Handle_WhenCashShortageExists_ShouldCreateAdjustmentOutTransaction()
    {
        // Arrange: المتوقع = 5,000، الفعلي = 4,250 -> عجز -750
        CashTransaction? addedAdjustment = null;
        _cashRepoMock
            .Setup(r => r.AddAsync(It.IsAny<CashTransaction>()))
            .Callback<CashTransaction>(ct =>
            {
                ct.TransactionId = 902;
                addedAdjustment = ct;
            })
            .ReturnsAsync((CashTransaction ct) => ct);

        // Act
        var result = await _sut.Handle(new ClosePeriodCommand(DefaultPeriodId, ActualCashYER: 4_250m, ClosingNotes: null), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data!.DifferenceYER.Should().Be(-750m);
        result.Data.AdjustmentTransactionId.Should().Be(902);

        addedAdjustment.Should().NotBeNull();
        addedAdjustment!.TransactionType.Should().Be(TransactionTypes.Adjustment);
        addedAdjustment.CashFlowDirection.Should().Be(CashFlowDirections.Out);
        addedAdjustment.IsIncome.Should().BeFalse();
        addedAdjustment.OriginalAmount.Should().Be(750m); // القيمة المطلقة موجبة
        addedAdjustment.AmountYer.Should().Be(750m);
        addedAdjustment.Notes.Should().Contain("عجز");
    }

    // يفحص حماية قيد CK_Period_ClosedAfterOpen عندما يكون التوقيت الحالي أقدم من وقت فتح الوردية بضبط ClosedAt = StartDate
    [Fact]
    public async Task Handle_WhenNowIsEarlierThanPeriodStartDate_ShouldClampClosedAtToStartDate()
    {
        // Arrange: وقت بداية الوردية متقدم بساعة عن _fixedNow
        var futureStartDate = _fixedNow.AddHours(1);
        var period = CreateOpenPeriod(openingCash: 5_000m, startDate: futureStartDate);
        SetupPeriod(period);

        // Act
        var result = await _sut.Handle(new ClosePeriodCommand(DefaultPeriodId, ActualCashYER: 5_000m, ClosingNotes: null), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        period.ClosedAt.Should().Be(futureStartDate);
        result.Data!.ClosedAt.Should().Be(futureStartDate);
    }

    // يفحص التراجع باستخدام CancellationToken.None وإرجاع 500 عند حدوث استثناء مفاجئ أثناء الإغلاق
    [Fact]
    public async Task Handle_WhenExceptionOccursInsideTransaction_ShouldRollbackWithNoneTokenAndReturn500()
    {
        // Arrange
        _unitOfWorkMock
            .Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("SQL Error"));

        // Act
        var result = await _sut.Handle(new ClosePeriodCommand(DefaultPeriodId, ActualCashYER: 5_000m, ClosingNotes: null), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(500);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
    }

    #endregion

    #region Helpers & Builders

    private void SetupPeriod(Period? period) =>
        _periodRepoMock
            .Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Period, bool>>>()))
            .ReturnsAsync(period);

    private void SetupCashMovements(params CashTransaction[] transactions)
    {
        _cashRepoMock
            .Setup(r => r.GetAllAsync(
                It.IsAny<Expression<Func<CashTransaction, It.IsAnyType>>>(),
                It.IsAny<Expression<Func<CashTransaction, bool>>?>(),
                It.IsAny<Func<IQueryable<CashTransaction>, IOrderedQueryable<CashTransaction>>?>()))
            .Returns(new InvocationFunc(invocation =>
            {
                var selector = ((LambdaExpression)invocation.Arguments[0]).Compile();
                var predicateExpr = invocation.Arguments[1] as Expression<Func<CashTransaction, bool>>;
                var filtered = predicateExpr is null ? transactions : transactions.Where(predicateExpr.Compile());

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

    private Period CreateOpenPeriod(decimal openingCash = 5_000m, bool isClosed = false, DateTime? startDate = null) =>
        new()
        {
            PeriodId = DefaultPeriodId,
            Name = "وردية صباحية",
            StartDate = startDate ?? _fixedNow.AddHours(-8),
            OpeningCashYer = openingCash,
            IsClosed = isClosed,
            IsActive = true
        };

    #endregion
}