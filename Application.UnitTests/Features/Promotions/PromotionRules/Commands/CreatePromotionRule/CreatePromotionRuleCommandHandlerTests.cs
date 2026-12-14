using System.Linq.Expressions;
using Application.Features.Promotions.PromotionRules.Commands.CreatePromotionRule;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Promotions.PromotionRules.Commands.CreatePromotionRule;

public class CreatePromotionRuleCommandHandlerTests
{
    private readonly Mock<IGenericRepository<PromotionRule>> _ruleRepoMock;
    private readonly Mock<IPromotionRepository> _promoRepoMock;
    private readonly Mock<IPromotionCacheService> _promoCacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;

    private readonly CreatePromotionRuleCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 26, 18, 0, 0);
    private const int DefaultUserId = 7;

    public CreatePromotionRuleCommandHandlerTests()
    {
        _ruleRepoMock = new Mock<IGenericRepository<PromotionRule>>();
        _promoRepoMock = new Mock<IPromotionRepository>();
        _promoCacheMock = new Mock<IPromotionCacheService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);

        SetupPromotions(new Promotion { PromoId = 5, IsActive = true, PromoType = new PromoType { TypeName = PromoTypes.PercentDiscount } });

        _sut = new CreatePromotionRuleCommandHandler(
            _ruleRepoMock.Object,
            _promoRepoMock.Object,
            _promoCacheMock.Object,
            _dateTimeMock.Object,
            _userMock.Object);
    }

    // يفحص رفض الإضافة برمز 401 إذا كان معرف المستخدم صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401Failure(int userId)
    {
        _userMock.Setup(u => u.UserId).Returns(userId);
        var result = await _sut.Handle(new CreatePromotionRuleCommand(5, 2m, 15m), CancellationToken.None);
        result.StatusCode.Should().Be(401);
        _ruleRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص إرجاع 404 إذا لم يوجد العرض، و400 إذا كان العرض معطلاً
    [Fact]
    public async Task Handle_WhenPromoNotFoundOrInactive_ShouldReturn404Or400()
    {
        SetupPromotions();
        (await _sut.Handle(new CreatePromotionRuleCommand(5, 2m, 15m), CancellationToken.None)).StatusCode.Should().Be(404);

        SetupPromotions(new Promotion { PromoId = 5, IsActive = false, PromoType = new PromoType { TypeName = PromoTypes.PercentDiscount } });
        (await _sut.Handle(new CreatePromotionRuleCommand(5, 2m, 15m), CancellationToken.None)).StatusCode.Should().Be(400);
    }

    // يفحص رفض نسبة خصم > 100% لعروض النسبة المئوية، ورفض القيم الصفرية أو الكسرية لعروض BOGO
    [Theory]
    [InlineData(PromoTypes.PercentDiscount, 1, 105)]
    [InlineData(PromoTypes.BOGO, 0, 1)]
    [InlineData(PromoTypes.BOGO, 2.5, 1)]
    [InlineData(PromoTypes.BOGO, 2, 1.5)]
    public async Task Handle_WhenRuleViolatesPromoTypeConstraints_ShouldReturn400WithoutSaving(
        string promoTypeName, decimal threshold, decimal reward)
    {
        SetupPromotions(new Promotion { PromoId = 5, IsActive = true, PromoType = new PromoType { TypeName = promoTypeName } });

        var result = await _sut.Handle(new CreatePromotionRuleCommand(5, threshold, reward), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        _ruleRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص إضافة قاعدة صالحة واستدعاء SaveChangesAsync فعلياً ومسح الكاش وإرجاع RuleId برمز 201 (اختبار للإصلاح الحرج!)
    [Fact]
    public async Task Handle_WhenValidRule_ShouldAddSaveClearCacheAndReturn201WithRuleId()
    {
        // Arrange
        PromotionRule? savedRule = null;
        _ruleRepoMock
            .Setup(r => r.AddAsync(It.IsAny<PromotionRule>()))
            .Callback<PromotionRule>(r =>
            {
                r.RuleId = 33;
                savedRule = r;
            })
            .ReturnsAsync((PromotionRule r) => r);

        // Act
        var result = await _sut.Handle(new CreatePromotionRuleCommand(5, 3m, 20m), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be(33);

        savedRule.Should().NotBeNull();
        savedRule!.ThresholdValue.Should().Be(3m);
        savedRule.RewardValue.Should().Be(20m);
        savedRule.CreatedBy.Should().Be(DefaultUserId);

        _ruleRepoMock.Verify(r => r.AddAsync(It.IsAny<PromotionRule>()), Times.Once);
        _ruleRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once); // التأكد من الحفظ الفعلي!
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Once);
    }

    private void SetupPromotions(params Promotion[] promos)
    {
        _promoRepoMock
            .Setup(r => r.GetAsync(
                It.IsAny<Expression<Func<Promotion, bool>>>(),
                It.IsAny<Expression<Func<Promotion, It.IsAnyType>>>()))
            .Returns(new InvocationFunc(invocation =>
            {
                var predicate = ((Expression<Func<Promotion, bool>>)invocation.Arguments[0]).Compile();
                var selector = ((LambdaExpression)invocation.Arguments[1]).Compile();
                var match = promos.FirstOrDefault(predicate);

                var resultType = invocation.Method.GetGenericArguments()[0];
                object? value = match is null ? null : selector.DynamicInvoke(match);

                var fromResult = typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(resultType);
                return fromResult.Invoke(null, new[] { value })!;
            }));
    }
}