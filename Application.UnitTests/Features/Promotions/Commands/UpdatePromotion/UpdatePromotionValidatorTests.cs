using System.Linq.Expressions;
using Application.Features.Promotions.Commands.UpdatePromotion;
using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Promotions.Commands.UpdatePromotion;

public class UpdatePromotionValidatorTests
{
    private readonly Mock<IGenericRepository<Promotion>> _promoRepoMock;
    private readonly UpdatePromotionValidator _validator;

    public UpdatePromotionValidatorTests()
    {
        _promoRepoMock = new Mock<IGenericRepository<Promotion>>();
        _promoRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Promotion, bool>>>()))
            .ReturnsAsync(false);

        _validator = new UpdatePromotionValidator(_promoRepoMock.Object);
    }

    // يفحص نجاح التحقق عند إرسال بيانات تعديل عرض صالحة مع السماح بنفس الاسم لنفس العرض نفسه
    [Fact]
    public async Task ValidateAsync_WhenCommandIsValid_ShouldBeValid()
    {
        // Arrange: نفس العرض (PromoId = 5) يحمل نفس الاسم في قاعدة البيانات -> يجب أن يُسمح به
        var existingSelf = new Promotion { PromoId = 5, PromoName = "عرض العيد" };
        _promoRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Promotion, bool>>>()))
            .ReturnsAsync((Expression<Func<Promotion, bool>> pred) => pred.Compile()(existingSelf));

        var command = CreateValidCommand();

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    // يفحص رفض التعديل إذا كان الاسم الجديد مسجلاً لعرض آخر مختلف (PromoId != cmd.PromoId)
    [Fact]
    public async Task ValidateAsync_WhenPromoNameBelongsToAnotherPromotion_ShouldFail()
    {
        // Arrange
        var otherPromo = new Promotion { PromoId = 99, PromoName = "عرض العيد" };
        _promoRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Promotion, bool>>>()))
            .ReturnsAsync((Expression<Func<Promotion, bool>> pred) => pred.Compile()(otherPromo));

        // Act
        var result = await _validator.ValidateAsync(CreateValidCommand());

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains("لعرض آخر مسبقاً"));
    }

    // يفحص رفض التعديل إذا كان رقم العرض <= 0 أو الاسم غير صالح أو الأولوية سالبة أو النهاية قبل البداية
    [Fact]
    public async Task ValidateAsync_WhenFieldsAreInvalid_ShouldFail()
    {
        // Arrange
        var badId = CreateValidCommand() with { PromoId = 0 };
        var badName = CreateValidCommand() with { PromoName = "أب" };
        var badPriority = CreateValidCommand() with { Priority = -1 };
        var endBeforeStart = CreateValidCommand() with { EndDate = new DateTime(2026, 3, 25) }; // قبل البداية 2026-04-01

        // Act
        var badIdResult = await _validator.ValidateAsync(badId);
        var badNameResult = await _validator.ValidateAsync(badName);
        var badPriorityResult = await _validator.ValidateAsync(badPriority);
        var badDateResult = await _validator.ValidateAsync(endBeforeStart);

        // Assert
        badIdResult.Errors.Should().Contain(e => e.PropertyName == nameof(UpdatePromotionCommand.PromoId));
        badNameResult.Errors.Should().Contain(e => e.PropertyName == nameof(UpdatePromotionCommand.PromoName));
        badPriorityResult.Errors.Should().Contain(e => e.PropertyName == nameof(UpdatePromotionCommand.Priority));
        badDateResult.Errors.Should().Contain(e => e.PropertyName == nameof(UpdatePromotionCommand.EndDate));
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