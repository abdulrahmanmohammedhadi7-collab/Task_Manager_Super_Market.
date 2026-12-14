using System.Linq.Expressions;
using Application.Features.Categories.Commands.ReactiveCategory;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Categories.Commands.ReactiveCategory;

public class ReactivateCategoryHandlerTests
{
    private readonly Mock<ICategoryRepository> _categoryRepoMock;
    private readonly Mock<IProductRepository> _productRepoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<ICategoryCacheService> _cacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;

    private readonly ReactivateCategoryHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 11, 30, 0);

    public ReactivateCategoryHandlerTests()
    {
        _categoryRepoMock = new Mock<ICategoryRepository>();
        _productRepoMock = new Mock<IProductRepository>();
        _userMock = new Mock<ICurrentUserService>();
        _cacheMock = new Mock<ICategoryCacheService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _categoryRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Category, bool>>>())).ReturnsAsync(true);
        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(false);

        _sut = new ReactivateCategoryHandler(
            _categoryRepoMock.Object,
            _userMock.Object,
            _cacheMock.Object,
            _productRepoMock.Object,
            _dateTimeMock.Object);
    }

    // يفحص رفض إعادة التفعيل إذا كان الأب معطلاً (400) أو يحتوي على منتجات نشطة (409)
    [Fact]
    public async Task Handle_WhenParentIsInactiveOrHasActiveProducts_ShouldFailWithoutSaving()
    {
        _categoryRepoMock.Setup(r => r.GetByIdAsync(2))
            .ReturnsAsync(new Category { CategoryId = 2, ParentCategoryId = 1, IsActive = false });

        // أب معطل
        _categoryRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Category, bool>>>())).ReturnsAsync(false);
        (await _sut.Handle(new ReactivateCategoryCommand(2), CancellationToken.None)).IsSuccess.Should().BeFalse();

        // أب فيه منتجات نشطة -> 409
        _categoryRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Category, bool>>>())).ReturnsAsync(true);
        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(true);
        (await _sut.Handle(new ReactivateCategoryCommand(2), CancellationToken.None)).StatusCode.Should().Be(409);

        _categoryRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص إعادة تفعيل قسم رئيسي (ParentCategoryId == null) دون Crash واستخدام توقيت اليمن (_dateTime.Now) ومسح الكاش (اختبار للإصلاحين #1 و #2!)
    [Fact]
    public async Task Handle_WhenReactivatingRootCategory_ShouldSucceedWithoutCheckingParentAndUseDateTimeProvider()
    {
        var root = new Category
        {
            CategoryId = 1,
            ParentCategoryId = null,
            IsActive = false,
            DeactivatedByUserId = 3,
            DeactivatedDate = _fixedNow.AddDays(-5)
        };
        _categoryRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(root);

        var result = await _sut.Handle(new ReactivateCategoryCommand(1), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        root.IsActive.Should().BeTrue();
        root.DeactivatedByUserId.Should().BeNull();
        root.DeactivatedDate.Should().BeNull();
        root.LastModified.Should().Be(_fixedNow); // توقيت اليمن من IDateTimeProvider
        root.UserModified.Should().Be(7);

        _productRepoMock.Verify(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>()), Times.Never);
        _categoryRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        _cacheMock.Verify(c => c.ClearCache(), Times.Once);
    }

    // يفحص نجاح إعادة تفعيل قسم فرعي أبوه نشط وخالٍ من المنتجات وتحديث بياناته ومسح الكاش
    [Fact]
    public async Task Handle_WhenReactivatingValidSubCategory_ShouldSucceedAndClearCache()
    {
        var child = new Category { CategoryId = 2, ParentCategoryId = 1, IsActive = false };
        _categoryRepoMock.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(child);

        var result = await _sut.Handle(new ReactivateCategoryCommand(2), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        child.IsActive.Should().BeTrue();
        child.LastModified.Should().Be(_fixedNow);
        _categoryRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        _cacheMock.Verify(c => c.ClearCache(), Times.Once);
    }
}