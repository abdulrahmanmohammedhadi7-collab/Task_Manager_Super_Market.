using System.Linq.Expressions;
using Application.Features.Promotions.Commands.CreatePromotion;
using Application.Interfaces.Persistence;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Promotions.Commands.CreatePromotion;

public class CreatePromotionValidatorTests
{
    private readonly Mock<IGenericRepository<Promotion>> _promoRepoMock;
    private readonly CreatePromotionValidator _validator;

    public CreatePromotionValidatorTests()
    {
        _promoRepoMock = new Mock<IGenericRepository<Promotion>>();
        _promoRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Promotion, bool>>>()))
            .ReturnsAsync(false);

        _validator = new CreatePromotionValidator(_promoRepoMock.Object);
    }

    // يفحص نجاح التحقق بالكامل عند إرسال بيانات عرض ترويجي صالحة
    [Fact]
    public async Task ValidateAsync_WhenCommandIsValid_ShouldBeValid()
    {
        // Arrange
        var command = CreateValidCommand();

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    // يفحص رفض اسم العرض إذا كان فارغاً أو أقل من 3 أحرف أو يحتوي على مسافات مزدوجة أو يتجاوز 150 حرفاً
    [Theory]
    [InlineData("")]
    [InlineData("أب")]
    [InlineData("عرض  رمضان")]
    public async Task ValidateAsync_WhenPromoNameFormatIsInvalid_ShouldFailOnPromoName(string invalidName)
    {
        // Arrange
        var command = CreateValidCommand() with { PromoName = invalidName };

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreatePromotionCommand.PromoName));
    }

    // يفحص رفض اسم العرض إذا كان مسجلاً مسبقاً في قاعدة البيانات
    [Fact]
    public async Task ValidateAsync_WhenPromoNameAlreadyExists_ShouldFailOnPromoName()
    {
        // Arrange
        _promoRepoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Promotion, bool>>>()))
            .ReturnsAsync(true);

        // Act
        var result = await _validator.ValidateAsync(CreateValidCommand());

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains("مسجل مسبقاً"));
    }

    // يفحص رفض العرض إذا كان تاريخ النهاية قبل تاريخ البداية أو كانت الأولوية سالبة
    [Fact]
    public async Task ValidateAsync_WhenEndDateBeforeStartDateOrNegativePriority_ShouldFail()
    {
        // Arrange
        var badDateCmd = CreateValidCommand() with
        {
            StartDate = new DateTime(2026, 4, 10),
            EndDate = new DateTime(2026, 4, 5)
        };
        var badPriorityCmd = CreateValidCommand() with { Priority = -1 };

        // Act & Assert
        (await _validator.ValidateAsync(badDateCmd)).Errors.Should().Contain(e => e.PropertyName == nameof(CreatePromotionCommand.EndDate));
        (await _validator.ValidateAsync(badPriorityCmd)).Errors.Should().Contain(e => e.PropertyName == nameof(CreatePromotionCommand.Priority));
    }

    // يفحص منع تكرار نفس الحد الأدنى للكمية (ThresholdValue) في قواعد نفس العرض
    [Fact]
    public async Task ValidateAsync_WhenRulesContainDuplicateThresholdValue_ShouldFailOnRules()
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            Rules = new[]
            {
                new CreatePromotionRulesCommand(ThresholdValue: 3m, RewardValue: 10m),
                new CreatePromotionRulesCommand(ThresholdValue: 3m, RewardValue: 15m)
            }
        };

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreatePromotionCommand.Rules));
    }

    // يفحص رفض القاعدة إذا كانت قيمة المكافأة صفراً أو سالبة أو كان الحد الأدنى للكمية سالباً
    [Theory]
    [InlineData(-1, 10)]
    [InlineData(1, 0)]
    [InlineData(1, -5)]
    public async Task ValidateAsync_WhenRuleValuesAreInvalid_ShouldFail(decimal threshold, decimal reward)
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            Rules = new[] { new CreatePromotionRulesCommand(threshold, reward) }
        };

        // Act & Assert
        (await _validator.ValidateAsync(command)).IsValid.Should().BeFalse();
    }

    // يفحص منع تكرار نفس المنتج أو القسم في TargetItemIds أو إرسال رقم غير صالح (<= 0)
    [Fact]
    public async Task ValidateAsync_WhenTargetItemIdsHasDuplicatesOrInvalidId_ShouldFail()
    {
        // Arrange
        var dupCmd = CreateValidCommand() with { TargetItemIds = new[] { 10, 10 } };
        var zeroIdCmd = CreateValidCommand() with { TargetItemIds = new[] { 10, 0 } };

        // Act & Assert
        (await _validator.ValidateAsync(dupCmd)).Errors.Should().Contain(e => e.PropertyName == nameof(CreatePromotionCommand.TargetItemIds));
        (await _validator.ValidateAsync(zeroIdCmd)).IsValid.Should().BeFalse();
    }

    #region Helper

    private static CreatePromotionCommand CreateValidCommand() =>
        new(
            PromoName: "عرض شهر رمضان",
            PromoTypeId: 1,
            TargetId: PromotionTargetConsts.Product,
            Priority: 1,
            StartDate: new DateTime(2026, 4, 1),
            EndDate: new DateTime(2026, 4, 30),
            Rules: new[] { new CreatePromotionRulesCommand(ThresholdValue: 2m, RewardValue: 15m) },
            TargetItemIds: new[] { 10, 11 });

    #endregion
}