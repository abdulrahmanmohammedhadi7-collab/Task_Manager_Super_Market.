using System.Collections;
using System.Linq.Expressions;
using Application.Features.Promotions.PormotionItems.Command.AddPromotionItems;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Promotions.PormotionItems.Command.AddPromotionItems;

public class AddPromotionItemsCommandHandlerTests
{
    private readonly Mock<IGenericRepository<PromotionItem>> _itemRepoMock;
    private readonly Mock<IPromotionRepository> _promoRepoMock;
    private readonly Mock<IGenericRepository<Product>> _productRepoMock;
    private readonly Mock<IGenericRepository<Category>> _categoryRepoMock;
    private readonly Mock<IPromotionCacheService> _promoCacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;

    private readonly AddPromotionItemsCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 26, 16, 0, 0);
    private const int DefaultUserId = 7;
    private const int DefaultPromoId = 5;

    public AddPromotionItemsCommandHandlerTests()
    {
        _itemRepoMock = new Mock<IGenericRepository<PromotionItem>>();
        _promoRepoMock = new Mock<IPromotionRepository>();
        _productRepoMock = new Mock<IGenericRepository<Product>>();
        _categoryRepoMock = new Mock<IGenericRepository<Category>>();
        _promoCacheMock = new Mock<IPromotionCacheService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(DefaultUserId);

        SetupPromotions(new Promotion { PromoId = DefaultPromoId, IsActive = true, TargetId = PromotionTargetConsts.Product });
        SetupProducts(new Product { ProductId = 10, IsActive = true }, new Product { ProductId = 11, IsActive = true });
        SetupCategories(new Category { CategoryId = 20, IsActive = true });
        SetupExistingPromoItems();

        _sut = new AddPromotionItemsCommandHandler(
            _itemRepoMock.Object,
            _promoRepoMock.Object,
            _productRepoMock.Object,
            _categoryRepoMock.Object,
            _promoCacheMock.Object,
            _dateTimeMock.Object,
            _userMock.Object);
    }

    // يفحص رفض العملية برمز 401 إذا كان معرف المستخدم صفراً أو سالباً
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401Failure(int userId)
    {
        // Arrange
        _userMock.Setup(u => u.UserId).Returns(userId);

        // Act
        var result = await _sut.Handle(new AddPromotionItemsCommand(DefaultPromoId, new[] { 10 }), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(401);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص إرجاع 404 إذا لم يوجد العرض، و400 إذا كان معطلاً أو نطاق استهدافه غير مدعوم
    [Fact]
    public async Task Handle_WhenPromoMissingInactiveOrUnsupportedTarget_ShouldReturnFailure()
    {
        // Not Found
        SetupPromotions();
        (await _sut.Handle(new AddPromotionItemsCommand(DefaultPromoId, new[] { 10 }), CancellationToken.None)).StatusCode.Should().Be(404);

        // Inactive
        SetupPromotions(new Promotion { PromoId = DefaultPromoId, IsActive = false, TargetId = PromotionTargetConsts.Product });
        (await _sut.Handle(new AddPromotionItemsCommand(DefaultPromoId, new[] { 10 }), CancellationToken.None)).StatusCode.Should().Be(400);

        // Unsupported Target
        SetupPromotions(new Promotion { PromoId = DefaultPromoId, IsActive = true, TargetId = 99 });
        (await _sut.Handle(new AddPromotionItemsCommand(DefaultPromoId, new[] { 10 }), CancellationToken.None)).StatusCode.Should().Be(400);
    }

    // يفحص رفض الإضافة برمز 400 إذا كان أحد المنتجات أو الأقسام المرسلة غير موجود أو معطلاً
    [Fact]
    public async Task Handle_WhenAnyTargetProductOrCategoryIsInactive_ShouldReturn400Failure()
    {
        // Product inactive
        SetupProducts(new Product { ProductId = 10, IsActive = true }, new Product { ProductId = 11, IsActive = false });
        var prodRes = await _sut.Handle(new AddPromotionItemsCommand(DefaultPromoId, new[] { 10, 11 }), CancellationToken.None);
        prodRes.IsSuccess.Should().BeFalse();
        prodRes.StatusCode.Should().Be(400);
        prodRes.ErrorMessage.Should().Contain("أحد المنتجات");

        // Category missing
        SetupPromotions(new Promotion { PromoId = DefaultPromoId, IsActive = true, TargetId = PromotionTargetConsts.Category });
        var catRes = await _sut.Handle(new AddPromotionItemsCommand(DefaultPromoId, new[] { 20, 99 }), CancellationToken.None);
        catRes.IsSuccess.Should().BeFalse();
        catRes.StatusCode.Should().Be(400);
        catRes.ErrorMessage.Should().Contain("أحد الأقسام");
    }

    // يفحص منع إضافة عنصر برمز 409 إذا كان مضافاً وفعّالاً بالفعل في نفس العرض دون حفظ أو مسح الكاش
    [Fact]
    public async Task Handle_WhenAnyRequestedItemIsAlreadyActiveInPromotion_ShouldReturn409Failure()
    {
        // Arrange
        SetupExistingPromoItems(new PromotionItem { PromoID = DefaultPromoId, ProductID = 10, IsActive = true });

        // Act
        var result = await _sut.Handle(new AddPromotionItemsCommand(DefaultPromoId, new[] { 10, 11 }), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("مضاف وفعّال بالفعل");
        _itemRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص إعادة تفعيل عنصر معطّل سابقاً بدلاً من تكراره + إضافة عنصر جديد معاً، والحفظ ومسح الكاش وإرجاع عدد العناصر المتأثرة (2) برمز 201
    [Fact]
    public async Task Handle_WhenOneItemWasPreviouslyInactiveAndOneIsNew_ShouldReactivateExistingAddNewAndClearCache()
    {
        // Arrange: المنتج 10 موجود سابقاً ومعطل، والمنتج 11 جديد بالكامل
        var oldInactiveItem = new PromotionItem
        {
            PromoID = DefaultPromoId,
            ProductID = 10,
            IsActive = false,
            DeactivatedByUserID = 3,
            DeactivatedDate = _fixedNow.AddDays(-5)
        };
        SetupExistingPromoItems(oldInactiveItem);

        var addedItems = new List<PromotionItem>();
        _itemRepoMock
            .Setup(r => r.AddAsync(It.IsAny<PromotionItem>()))
            .Callback<PromotionItem>(i => addedItems.Add(i))
            .ReturnsAsync((PromotionItem i) => i);

        // Act
        var result = await _sut.Handle(new AddPromotionItemsCommand(DefaultPromoId, new[] { 10, 11 }), CancellationToken.None);

        // Assert: النتيجة
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be(2);

        // Assert: إعادة تفعيل العنصر القديم (10)
        oldInactiveItem.IsActive.Should().BeTrue();
        oldInactiveItem.DeactivatedByUserID.Should().BeNull();
        oldInactiveItem.DeactivatedDate.Should().BeNull();
        oldInactiveItem.LastModified.Should().Be(_fixedNow);
        oldInactiveItem.UserModified.Should().Be(DefaultUserId);

        // Assert: إضافة العنصر الجديد فقط (11)
        addedItems.Should().ContainSingle();
        addedItems[0].PromoID.Should().Be(DefaultPromoId);
        addedItems[0].ProductID.Should().Be(11);
        addedItems[0].CategoryID.Should().BeNull();
        addedItems[0].IsActive.Should().BeTrue();

        _itemRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Once);
    }

    // يفحص إضافة قسم بنجاح عندما يكون نطاق استهداف العرض هو الأقسام (CategoryID != null و ProductID == null)
    [Fact]
    public async Task Handle_WhenCategoryTarget_ShouldAddPromotionItemWithCategoryIdOnlyAndClearCache()
    {
        // Arrange
        SetupPromotions(new Promotion { PromoId = DefaultPromoId, IsActive = true, TargetId = PromotionTargetConsts.Category });
        var addedItems = new List<PromotionItem>();
        _itemRepoMock
            .Setup(r => r.AddAsync(It.IsAny<PromotionItem>()))
            .Callback<PromotionItem>(i => addedItems.Add(i))
            .ReturnsAsync((PromotionItem i) => i);

        // Act
        var result = await _sut.Handle(new AddPromotionItemsCommand(DefaultPromoId, new[] { 20 }), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data.Should().Be(1);
        addedItems.Should().ContainSingle();
        addedItems[0].CategoryID.Should().Be(20);
        addedItems[0].ProductID.Should().BeNull();
        _promoCacheMock.Verify(c => c.ClearCache(), Times.Once);
    }

    #region Helpers

    private void SetupPromotions(params Promotion[] promos) => SetupProjectedGet(_promoRepoMock, promos);
    private void SetupProducts(params Product[] products) => SetupProjectedGetAll(_productRepoMock, products);
    private void SetupCategories(params Category[] categories) => SetupProjectedGetAll(_categoryRepoMock, categories);

    private void SetupExistingPromoItems(params PromotionItem[] items) =>
        _itemRepoMock
            .Setup(r => r.GetListTrackedAsync(It.IsAny<Expression<Func<PromotionItem, bool>>>()))
            .ReturnsAsync((Expression<Func<PromotionItem, bool>> pred) => items.Where(pred.Compile()).ToList());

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

    #endregion
}