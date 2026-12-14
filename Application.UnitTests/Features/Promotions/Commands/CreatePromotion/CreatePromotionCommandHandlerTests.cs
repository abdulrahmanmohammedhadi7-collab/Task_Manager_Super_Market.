using System.Collections;
using System.Linq.Expressions;
using Application.Features.Promotions.Commands.CreatePromotion;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Promotions.Commands.CreatePromotion;

public class CreatePromotionCommandHandlerTests
{
    private readonly Mock<IGenericRepository<Promotion>> _promoRepoMock;
    private readonly Mock<IGenericRepository<PromoType>> _promoTypeRepoMock;
    private readonly Mock<IGenericRepository<PromotionTarget>> _targetRepoMock;
    private readonly Mock<IProductRepository> _productRepoMock;
    private readonly Mock<ICategoryRepository> _categoryRepoMock;
    private readonly Mock<IPromotionCacheService> _promoCacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;

    private readonly CreatePromotionCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 26, 13, 0, 0);
    private const int DefaultUserId = 7;

    public CreatePromotionCommandHandlerTests()
    {
        _promoRepoMock = new Mock<IGenericRepository<Promotion>>();
        _promoTypeRepoMock = new Mock<IGenericRepository<PromoType>>();
        _targetRepoMock = new Mock<IGenericRepository<PromotionTarget>>();
        _productRepoMock = new Mock<IProductRepository>();
        _categoryRepoMock = new Mock<ICategoryRepository>();
        _promoCacheMock = new Mock<IPromotionCacheService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        SetupPromoTypes(
            new PromoType { PromoTypeId = 1, TypeName = PromoTypes.PercentDiscount, IsActive = true },
            new PromoType { PromoTypeId = 2, TypeName = PromoTypes.BOGO, IsActive = true });

        SetupTargets(
            new PromotionTarget { TargetId = PromotionTargetConsts.Product, TargetName = "منتجات", IsActive = true },
            new PromotionTarget { TargetId = PromotionTargetConsts.Category, TargetName = "أقسام", IsActive = true });

        SetupProducts(
            new Product { ProductId = 10, IsActive = true },
            new Product { ProductId = 11, IsActive = true });

        SetupCategories(
            new Category { CategoryId = 5, IsActive = true },
            new Category { CategoryId = 6, IsActive = true });

        _sut = new CreatePromotionCommandHandler(
            _promoRepoMock.Object,
            _promoTypeRepoMock.Object,
            _targetRepoMock.Object,
            _productRepoMock.Object,
            _categoryRepoMock.Object,
            _promoCacheMock.Object,
            _dateTimeMock.Object,
            _userMock.Object,
            _unitOfWorkMock.Object);
    }

    #region 1. حالات الرفض وفحص قواعد العروض

    // يفحص رفض الإنشاء برمز 401 إذا كان معرف المستخدم صفراً أو سالباً وعدم مسح الكاش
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

    // يفحص رفض العرض إذا كان نوع العرض غير موجود أو معطلاً
    [Fact]
    public async Task Handle_WhenPromoTypeIsMissingOrInactive_ShouldReturn400Failure()
    {
        // Arrange
        SetupPromoTypes(new PromoType { PromoTypeId = 1, TypeName = PromoTypes.PercentDiscount, IsActive = false });

        // Act
        var result = await _sut.Handle(CreateValidCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("نوع العرض");
    }

    // يفحص رفض العرض إذا كان نطاق الاستهداف معطلاً أو غير مدعوم (ليس منتجاً ولا قسماً)
    [Fact]
    public async Task Handle_WhenTargetIsUnsupported_ShouldReturn400Failure()
    {
        // Arrange
        SetupTargets(new PromotionTarget { TargetId = 99, TargetName = "كل الفاتورة", IsActive = true });
        var command = CreateValidCommand() with { TargetId = 99 };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("المنتجات أو الأقسام فقط");
    }

    // يفحص رفض عرض النسبة المئوية إذا تجاوزت نسبة الخصم 100%
    [Fact]
    public async Task Handle_WhenPercentDiscountExceeds100_ShouldReturn400Failure()
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            PromoTypeId = 1,
            Rules = new[] { new CreatePromotionRulesCommand(1m, RewardValue: 120m) }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("100%");
    }

    // يفحص رفض عرض BOGO إذا كان الحد الأدنى صفراً أو كانت المكافأة صفراً أو تحتوي على كسور عشرية
    [Theory]
    [InlineData(0, 1)]    // Threshold = 0
    [InlineData(2, 0)]    // Reward = 0
    [InlineData(2.5, 1)]  // كسر في Threshold
    [InlineData(2, 1.5)]  // كسر في Reward
    public async Task Handle_WhenBogoRuleIsZeroOrFractional_ShouldReturn400Failure(decimal threshold, decimal reward)
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            PromoTypeId = 2, // BOGO
            Rules = new[] { new CreatePromotionRulesCommand(threshold, reward) }
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
    }

    // يفحص رفض العرض إذا كان أحد المنتجات أو الأقسام المستهدفة غير موجود أو معطلاً وعدم حفظ أي شيء
    [Fact]
    public async Task Handle_WhenAnyTargetProductOrCategoryIsInactive_ShouldReturn400WithoutSaving()
    {
        // Arrange 1: منتج غير فعال
        SetupProducts(new Product { ProductId = 10, IsActive = true }, new Product { ProductId = 11, IsActive = false });
        var prodRes = await _sut.Handle(CreateValidCommand(), CancellationToken.None);
        prodRes.IsSuccess.Should().BeFalse();
        prodRes.ErrorMessage.Should().Contain("أحد المنتجات");

        // Arrange 2: قسم غير فعال
        SetupCategories(new Category { CategoryId = 5, IsActive = true }); // القسم 6 مفقود
        var catCmd = CreateValidCommand() with { TargetId = PromotionTargetConsts.Category, TargetItemIds = new[] { 5, 6 } };
        var catRes = await _sut.Handle(catCmd, CancellationToken.None);
        catRes.IsSuccess.Should().BeFalse();
        catRes.ErrorMessage.Should().Contain("أحد الأقسام");

        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    #endregion

    #region 2. المسارات السعيدة (منتجات + أقسام + مسح الكاش)

    // يفحص إنشاء عرض نسبة مئوية على منتجات: حفظ الرأس والقواعد وربط ProductID مع ترك CategoryID فارغاً ومسح الكاش فوراً وإرجاع 201
    [Fact]
    public async Task Handle_WhenValidProductPercentPromo_ShouldSavePromotionClearCacheAndReturn201()
    {
        // Arrange
        Promotion? savedPromo = null;
        _promoRepoMock
            .Setup(r => r.AddAsync(It.IsAny<Promotion>()))
            .Callback<Promotion>(p =>
            {
                p.PromoId = 77;
                savedPromo = p;
            })
            .ReturnsAsync((Promotion p) => p);

        var command = CreateValidCommand() with { PromoName = "  عرض الصيف  " };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be(77);

        savedPromo.Should().NotBeNull();
        savedPromo!.PromoName.Should().Be("عرض الصيف");
        savedPromo.CreatedBy.Should().Be(DefaultUserId);
        savedPromo.PromotionRules.Should().ContainSingle();
        savedPromo.PromotionItems.Should().HaveCount(2);
        savedPromo.PromotionItems.Should().OnlyContain(i => i.ProductID.HasValue && i.CategoryID == null);

        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Once);
    }

    // يفحص إنشاء عرض BOGO على أقسام: ربط CategoryID مع ترك ProductID فارغاً وإزالة التكرار من TargetItemIds ومسح الكاش
    [Fact]
    public async Task Handle_WhenValidCategoryBogoPromo_ShouldSetCategoryIdsOnlyClearCacheAndReturn201()
    {
        // Arrange
        Promotion? savedPromo = null;
        _promoRepoMock
            .Setup(r => r.AddAsync(It.IsAny<Promotion>()))
            .Callback<Promotion>(p =>
            {
                p.PromoId = 88;
                savedPromo = p;
            })
            .ReturnsAsync((Promotion p) => p);

        var command = CreateValidCommand() with
        {
            PromoTypeId = 2, // BOGO
            TargetId = PromotionTargetConsts.Category,
            Rules = new[] { new CreatePromotionRulesCommand(ThresholdValue: 2m, RewardValue: 1m) },
            TargetItemIds = new[] { 5, 6, 5 } // مكرر 5 -> يُزال التكرار
        };

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be(88);

        savedPromo!.PromotionItems.Should().HaveCount(2);
        savedPromo.PromotionItems.Should().OnlyContain(i => i.CategoryID.HasValue && i.ProductID == null);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Once);
    }

    #endregion

    #region Helpers & Builders

    private void SetupPromoTypes(params PromoType[] types) => SetupProjectedGet(_promoTypeRepoMock, types);
    private void SetupTargets(params PromotionTarget[] targets) => SetupProjectedGet(_targetRepoMock, targets);
    private void SetupProducts(params Product[] products) => SetupProjectedGetAll(_productRepoMock, products);
    private void SetupCategories(params Category[] categories) => SetupProjectedGetAll(_categoryRepoMock, categories);

    private static void SetupProjectedGet<TRepo, TEntity>(Mock<TRepo> repoMock, IEnumerable<TEntity> source)
        where TRepo : class, IGenericRepository<TEntity>
        where TEntity : class
    {
        repoMock
            .Setup(r => r.GetAsync(
                It.IsAny<Expression<Func<TEntity, bool>>>(),
                It.IsAny<Expression<Func<TEntity, It.IsAnyType>>>()))
            .Returns(new InvocationFunc(invocation =>
            {
                var predicate = ((Expression<Func<TEntity, bool>>)invocation.Arguments[0]).Compile();
                var selector = ((LambdaExpression)invocation.Arguments[1]).Compile();
                var match = source.FirstOrDefault(predicate);

                var resultType = invocation.Method.GetGenericArguments()[0];
                object? value = match is null ? null : selector.DynamicInvoke(match);

                var fromResult = typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(resultType);
                return fromResult.Invoke(null, new[] { value })!;
            }));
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

    private static CreatePromotionCommand CreateValidCommand() =>
        new(
            PromoName: "عرض رمضان",
            PromoTypeId: 1,
            TargetId: PromotionTargetConsts.Product,
            Priority: 1,
            StartDate: new DateTime(2026, 4, 1),
            EndDate: new DateTime(2026, 4, 30),
            Rules: new[] { new CreatePromotionRulesCommand(ThresholdValue: 2m, RewardValue: 15m) },
            TargetItemIds: new[] { 10, 11 });

    #endregion
}