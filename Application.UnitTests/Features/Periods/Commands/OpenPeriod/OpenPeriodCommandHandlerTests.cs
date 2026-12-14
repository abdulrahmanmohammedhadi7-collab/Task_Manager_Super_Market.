using System.Linq.Expressions;
using Application.Features.Periods.Commands.OpenNewPeriod;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Periods.Commands.OpenPeriod;

public class OpenPeriodCommandHandlerTests
{
    private readonly Mock<IPeriodRepository> _periodRepoMock;
    private readonly Mock<IGenericRepository<Register>> _registerRepoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;

    private readonly OpenPeriodCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 26, 8, 0, 0);
    private const int DefaultUserId = 7;
    private const int DefaultRegisterId = 1;

    public OpenPeriodCommandHandlerTests()
    {
        _periodRepoMock = new Mock<IPeriodRepository>();
        _registerRepoMock = new Mock<IGenericRepository<Register>>();
        _userMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        // تجهيز الحالة السعيدة الافتراضية
        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);
        SetupRegisters(new Register { RegisterId = DefaultRegisterId, IsActive = true, Location = new Location { IsActive = true } });
        SetupExistingPeriods(); // لا توجد ورديات مفتوحة افتراضياً
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        _sut = new OpenPeriodCommandHandler(
            _periodRepoMock.Object,
            _registerRepoMock.Object,
            _userMock.Object,
            _unitOfWorkMock.Object,
            _dateTimeMock.Object);
    }

    #region 1. حالات الرفض وشروط فتح الوردية

    // يفحص رفض فتح الوردية برمز 401 إذا كان معرف المستخدم صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401Failure(int userId)
    {
        // Arrange
        _userMock.Setup(u => u.UserId).Returns(userId);

        // Act
        var result = await _sut.Handle(new OpenPeriodCommand(DefaultRegisterId, "وردية صباحية", 5_000m), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(401);
    }

    // يفحص رفض فتح الوردية برمز 400 إذا كان اسم الوردية فارغاً أو كان الرصيد الافتتاحي سالباً
    [Theory]
    [InlineData("", 5000, "اسم الوردية")]
    [InlineData("   ", 5000, "اسم الوردية")]
    [InlineData("وردية صباحية", -100, "لا يمكن أن يكون سالباً")]
    public async Task Handle_WhenNameIsEmptyOrOpeningCashIsNegative_ShouldReturn400Failure(
        string name, decimal openingCash, string expectedError)
    {
        // Act
        var result = await _sut.Handle(new OpenPeriodCommand(DefaultRegisterId, name, openingCash), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain(expectedError);
    }

    // يفحص إرجاع 404 إذا لم يوجد جهاز الكاشير (Register) المطلوب
    [Fact]
    public async Task Handle_WhenRegisterDoesNotExist_ShouldReturn404Failure()
    {
        // Arrange
        SetupRegisters(); // فارغ

        // Act
        var result = await _sut.Handle(new OpenPeriodCommand(DefaultRegisterId, "وردية صباحية", 0m), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(404);
    }

    // يفحص رفض فتح الوردية برمز 400 إذا كان جهاز الكاشير معطّلاً أو الفرع التابع له معطّلاً
    [Theory]
    [InlineData(false, true, "جهاز الكاشير هذا معطّل")]
    [InlineData(true, false, "الفرع التابع له هذا الجهاز معطّل")]
    public async Task Handle_WhenRegisterOrLocationIsInactive_ShouldReturn400Failure(
        bool isRegisterActive, bool isLocationActive, string expectedError)
    {
        // Arrange
        SetupRegisters(new Register
        {
            RegisterId = DefaultRegisterId,
            IsActive = isRegisterActive,
            Location = new Location { IsActive = isLocationActive }
        });

        // Act
        var result = await _sut.Handle(new OpenPeriodCommand(DefaultRegisterId, "وردية صباحية", 0m), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain(expectedError);
    }

    // يفحص منع الكاشير برمز 409 من فتح وردية جديدة إذا كانت لديه وردية أخرى مفتوحة حالياً
    [Fact]
    public async Task Handle_WhenUserAlreadyHasOpenPeriod_ShouldReturn409Failure()
    {
        // Arrange: نفس الكاشير لديه وردية مفتوحة على جهاز آخر (RegisterId = 9)
        SetupExistingPeriods(new Period
        {
            PeriodId = 10,
            RegisterId = 9,
            OpenedByUserId = DefaultUserId,
            IsClosed = false,
            IsActive = true
        });

        // Act
        var result = await _sut.Handle(new OpenPeriodCommand(DefaultRegisterId, "وردية ثانية", 0m), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("لديك وردية مفتوحة حالياً");
        _periodRepoMock.Verify(r => r.AddAsync(It.IsAny<Period>()), Times.Never);
    }

    // يفحص منع فتح وردية جديدة برمز 409 إذا كان على نفس جهاز الكاشير (RegisterId) وردية مفتوحة لموظف آخر (اختبار للإصلاح #2)
    [Fact]
    public async Task Handle_WhenRegisterAlreadyHasOpenPeriodByAnotherCashier_ShouldReturn409Failure()
    {
        // Arrange: الموظف 99 فاتح وردية على نفس الجهاز رقم 1
        SetupExistingPeriods(new Period
        {
            PeriodId = 11,
            RegisterId = DefaultRegisterId,
            OpenedByUserId = 99,
            IsClosed = false,
            IsActive = true
        });

        // Act
        var result = await _sut.Handle(new OpenPeriodCommand(DefaultRegisterId, "وردية متداخلة", 0m), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("جهاز الكاشير هذا عليه وردية مفتوحة");
        _periodRepoMock.Verify(r => r.AddAsync(It.IsAny<Period>()), Times.Never);
    }

    #endregion

    #region 2. المسار السعيد والحالات الحدية

    // يفحص نجاح فتح الوردية برمز 201 عند وجود ورديات سابقة مغلقة فقط، مع قص مسافات الاسم وتقريب الرصيد الافتتاحي لخانتين
    [Fact]
    public async Task Handle_WhenValidRequestWithPreviousClosedPeriods_ShouldCreatePeriodAndReturn201()
    {
        // Arrange: توجد وردية سابقة مغلقة لنفس المستخدم ونفس الجهاز -> لا يجب أن تمنع فتح وردية جديدة
        SetupExistingPeriods(new Period
        {
            PeriodId = 1,
            RegisterId = DefaultRegisterId,
            OpenedByUserId = DefaultUserId,
            IsClosed = true,
            IsActive = true
        });

        Period? savedPeriod = null;
        _periodRepoMock
            .Setup(r => r.AddAsync(It.IsAny<Period>()))
            .Callback<Period>(p =>
            {
                p.PeriodId = 42;
                savedPeriod = p;
            })
            .ReturnsAsync((Period p) => p);

        var command = new OpenPeriodCommand(DefaultRegisterId, "  وردية الصباح  ", OpeningCashYER: 5_000.556m);

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be(42);

        savedPeriod.Should().NotBeNull();
        savedPeriod!.RegisterId.Should().Be(DefaultRegisterId);
        savedPeriod.Name.Should().Be("وردية الصباح");
        savedPeriod.StartDate.Should().Be(_fixedNow);
        savedPeriod.OpenedByUserId.Should().Be(DefaultUserId);
        savedPeriod.OpeningCashYer.Should().Be(5_000.56m);
        savedPeriod.IsClosed.Should().BeFalse();
        savedPeriod.IsActive.Should().BeTrue();
        savedPeriod.ClosedAt.Should().BeNull();
        savedPeriod.ClosedByUserId.Should().BeNull();
        savedPeriod.ExpectedCashYer.Should().BeNull();
        savedPeriod.ActualCashYer.Should().BeNull();

        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // يفحص السماح بفتح وردية برصيد افتتاحي يساوي صفراً تماماً (درج فارغ)
    [Fact]
    public async Task Handle_WhenOpeningCashIsZero_ShouldSucceed()
    {
        // Arrange
        _periodRepoMock
            .Setup(r => r.AddAsync(It.IsAny<Period>()))
            .Callback<Period>(p => p.PeriodId = 43)
            .ReturnsAsync((Period p) => p);

        // Act
        var result = await _sut.Handle(new OpenPeriodCommand(DefaultRegisterId, "وردية المساء", 0m), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be(43);
    }

    #endregion

    #region Helpers

    private void SetupExistingPeriods(params Period[] periods) =>
        _periodRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Period, bool>>>()))
            .ReturnsAsync((Expression<Func<Period, bool>> pred) => periods.Any(pred.Compile()));

    private void SetupRegisters(params Register[] registers)
    {
        _registerRepoMock
            .Setup(r => r.GetAsync(
                It.IsAny<Expression<Func<Register, bool>>>(),
                It.IsAny<Expression<Func<Register, It.IsAnyType>>>()))
            .Returns(new InvocationFunc(invocation =>
            {
                var predicate = ((Expression<Func<Register, bool>>)invocation.Arguments[0]).Compile();
                var selector = ((LambdaExpression)invocation.Arguments[1]).Compile();
                var match = registers.FirstOrDefault(predicate);

                var resultType = invocation.Method.GetGenericArguments()[0];
                object? value = match is null ? null : selector.DynamicInvoke(match);

                var fromResult = typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(resultType);
                return fromResult.Invoke(null, new[] { value })!;
            }));
    }

    #endregion
}