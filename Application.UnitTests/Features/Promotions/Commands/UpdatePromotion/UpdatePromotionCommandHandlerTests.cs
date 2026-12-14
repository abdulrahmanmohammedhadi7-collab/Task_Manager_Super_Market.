using System.Linq.Expressions;
using Application.Features.Promotions.Commands.UpdatePromotion;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Promotions.Commands.UpdatePromotion;

public class UpdatePromotionCommandHandlerTests
{
    private readonly Mock<IGenericRepository<Promotion>> _promoRepoMock;
    private readonly Mock<IPromotionCacheService> _promoCacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;

    private readonly UpdatePromotionCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 26, 14, 0, 0);
    private const int DefaultUserId = 7;

    public UpdatePromotionCommandHandlerTests()
    {
        _promoRepoMock = new Mock<IGenericRepository<Promotion>>();
        _promoCacheMock = new Mock<IPromotionCacheService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);

        _sut = new UpdatePromotionCommandHandler(
            _promoRepoMock.Object,
            _promoCacheMock.Object,
            _dateTimeMock.Object,
            _userMock.Object);
    }

    // يفحص رفض التعديل برمز 401 إذا كان معرف المستخدم صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401AndNotClearCache(int userId)
    {
        // Arrange
        _userMock.Setup(u => u.UserId).Returns(userId);

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(401);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص إرجاع 404 إذا لم يوجد العرض المطلوب تعديله وعدم حفظ أو مسح الكاش
    [Fact]
    public async Task Handle_WhenPromotionNotFound_ShouldReturn404Failure()
    {
        // Arrange
        _promoRepoMock
            .Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Promotion, bool>>>()))
            .ReturnsAsync((Promotion?)null);

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(404);
        _promoRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص رفض تعديل عرض معطّل (IsActive == false) برمز 400
    [Fact]
    public async Task Handle_WhenPromotionIsInactive_ShouldReturn400Failure()
    {
        // Arrange
        _promoRepoMock
            .Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Promotion, bool>>>()))
            .ReturnsAsync(new Promotion { PromoId = 5, IsActive = false });

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("لا يمكن تعديل عرض معطّل");
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص نجاح تعديل بيانات العرض وقص مسافات الاسم وتحديث بيانات التدقيق ومسح الكاش فوراً
    [Fact]
    public async Task Handle_WhenValidActivePromotion_ShouldUpdateSaveAndClearCache()
    {
        // Arrange
        var promo = new Promotion { PromoId = 5, PromoName = "قديم", IsActive = true };
        _promoRepoMock
            .Setup(r => r.GetTrackedAsync(It.IsAny<Expression<Func<Promotion, bool>>>()))
            .ReturnsAsync(promo);

        var command = CreateValidCommand() with { PromoName = "  عرض جديد  ", Priority = 3 };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(200);

        promo.PromoName.Should().Be("عرض جديد");
        promo.StartDate.Should().Be(command.StartDate);
        promo.EndDate.Should().Be(command.EndDate);
        promo.Priority.Should().Be(3);
        promo.LastModified.Should().Be(_fixedNow);
        promo.UserModified.Should().Be(DefaultUserId);

        _promoRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Once);
    }

    #region Helper

    private static UpdatePromotionCommand CreateValidCommand() =>
        new(
            PromoId: 5,
            PromoName: "عرض العيد",
            StartDate: new DateTime(2026, 4, 1),
            EndDate: new DateTime(2026, 4, 15),
            Priority: 1);

    #endregion
}