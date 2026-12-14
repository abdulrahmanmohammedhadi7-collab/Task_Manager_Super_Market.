using System.Linq.Expressions;
using Application.Features.Periods.Commands.DeactivatePeriod;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Periods.Commands.DeactivatePeriod;

public class DeactivatePeriodCommandHandlerTests
{
    private readonly Mock<IPeriodRepository> _periodRepoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;

    private readonly DeactivatePeriodCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 26, 10, 0, 0);
    private const int DefaultUserId = 7;
    private const int DefaultPeriodId = 5;

    public DeactivatePeriodCommandHandlerTests()
    {
        _periodRepoMock = new Mock<IPeriodRepository>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);

        SetupPeriod(CreateOpenActivePeriod());
        SetupLinkedConflict(null);

        _sut = new DeactivatePeriodCommandHandler(
            _periodRepoMock.Object,
            _userMock.Object,
            _dateTimeMock.Object,
            _unitOfWorkMock.Object);
    }

    // يفحص رفض التعطيل برمز 401 إذا كان معرف المستخدم صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401Failure(int userId)
    {
        // Arrange
        _userMock.Setup(u => u.UserId).Returns(userId);

        // Act
        var result = await _sut.Handle(new DeactivatePeriodCommand(DefaultPeriodId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(401);
        _periodRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص إرجاع 404 إذا كانت الوردية المطلوبة غير موجودة
    [Fact]
    public async Task Handle_WhenPeriodDoesNotExist_ShouldReturn404Failure()
    {
        // Arrange
        SetupPeriod(null);

        // Act
        var result = await _sut.Handle(new DeactivatePeriodCommand(DefaultPeriodId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(404);
    }

    // يفحص إرجاع 409 إذا كانت الوردية معطلة مسبقاً
    [Fact]
    public async Task Handle_WhenPeriodIsAlreadyDeactivated_ShouldReturn409Failure()
    {
        // Arrange
        SetupPeriod(CreateOpenActivePeriod(isActive: false));

        // Act
        var result = await _sut.Handle(new DeactivatePeriodCommand(DefaultPeriodId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("معطلة مسبقاً");
    }

    // يفحص منع تعطيل وردية مغلقة برمز 409 حفاظاً على السجلات المحاسبية
    [Fact]
    public async Task Handle_WhenPeriodIsClosed_ShouldReturn409Failure()
    {
        // Arrange
        SetupPeriod(CreateOpenActivePeriod(isClosed: true));

        // Act
        var result = await _sut.Handle(new DeactivatePeriodCommand(DefaultPeriodId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("لا يمكن تعطيل وردية مغلقة");
    }

    // يفحص منع تعطيل الوردية برمز 409 إذا وُجدت سجلات مرتبطة بها (فواتير أو حركات صندوق) دون حفظ أي تعديل
    [Fact]
    public async Task Handle_WhenPeriodHasLinkedRecords_ShouldReturn409WithoutSaving()
    {
        // Arrange
        SetupLinkedConflict("فواتير مبيعات");

        // Act
        var result = await _sut.Handle(new DeactivatePeriodCommand(DefaultPeriodId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("فواتير مبيعات");
        _periodRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص نجاح التعطيل المنطقي لوردية مفتوحة وفارغة وتحديث جميع حقول التدقيق (IsActive, DeactivatedByUserId, DeactivatedDate)
    [Fact]
    public async Task Handle_WhenOpenEmptyPeriod_ShouldDeactivateAndSave()
    {
        // Arrange
        var period = CreateOpenActivePeriod();
        SetupPeriod(period);

        // Act
        var result = await _sut.Handle(new DeactivatePeriodCommand(DefaultPeriodId), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data.Should().BeTrue();
        result.StatusCode.Should().Be(200);

        period.IsActive.Should().BeFalse();
        period.DeactivatedByUserId.Should().Be(DefaultUserId);
        period.DeactivatedDate.Should().Be(_fixedNow);
        period.LastModified.Should().Be(_fixedNow);
        period.UserModified.Should().Be(DefaultUserId);

        _periodRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }

    #region Helpers

    private void SetupPeriod(Period? period) =>
        _periodRepoMock
            .Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Period, bool>>>()))
            .ReturnsAsync(period);

    private void SetupLinkedConflict(string? reason) =>
        _periodRepoMock
            .Setup(r => r.GetLinkedRecordsConflictReasonAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(reason);

    private static Period CreateOpenActivePeriod(bool isActive = true, bool isClosed = false) =>
        new()
        {
            PeriodId = DefaultPeriodId,
            IsActive = isActive,
            IsClosed = isClosed
        };

    #endregion
}