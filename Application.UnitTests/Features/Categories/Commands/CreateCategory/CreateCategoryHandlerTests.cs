using System.Linq.Expressions;
using Application.Features.Categories.Commands.CreateCategory;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Categories.Commands.CreateCategory;

public class CreateCategoryHandlerTests
{
    private readonly Mock<ICategoryRepository> _categoryRepoMock;
    private readonly Mock<IProductRepository> _productRepoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<ICategoryCacheService> _cacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;

    private readonly CreateCategoryHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 9, 0, 0);

    public CreateCategoryHandlerTests()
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

        _sut = new CreateCategoryHandler(
            _categoryRepoMock.Object,
            _userMock.Object,
            _cacheMock.Object,
            _dateTimeMock.Object,
            _productRepoMock.Object);
    }

    // يفحص رفض الإنشاء برمز 401 إذا كان معرف المستخدم صفراً أو سالباً
    [Fact]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401Failure()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new CreateCategoryCommand("قسم جديد", null), CancellationToken.None)).StatusCode.Should().Be(401);
        _cacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص رفض إنشاء قسم فرعي برمز 400 إذا كان القسم الأب غير موجود أو معطلاً
    [Fact]
    public async Task Handle_WhenParentCategoryIsInactiveOrMissing_ShouldReturn400WithoutSaving()
    {
        _categoryRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Category, bool>>>())).ReturnsAsync(false);

        var result = await _sut.Handle(new CreateCategoryCommand("عصائر", ParentCategoryId: 5), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        _categoryRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص حماية قاعدة Leaf Category: منع إضافة قسم فرعي برمز 409 تحت قسم يحتوي على منتجات نشطة
    [Fact]
    public async Task Handle_WhenParentCategoryHasActiveProducts_ShouldReturn409WithoutSaving()
    {
        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(true);

        var result = await _sut.Handle(new CreateCategoryCommand("عصائر", ParentCategoryId: 5), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(409);
        result.ErrorMessage.Should().Contain("يحتوي على منتجات نشطة");
        _categoryRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
        _cacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص إنشاء قسم رئيسي أو فرعي صالح وقص مسافات الاسم والحفظ ومسح كاش الأقسام وإرجاع 201
    [Fact]
    public async Task Handle_WhenValidSubCategory_ShouldCreateSaveClearCacheAndReturn201()
    {
        Category? saved = null;
        _categoryRepoMock
            .Setup(r => r.AddAsync(It.IsAny<Category>()))
            .Callback<Category>(c => { c.CategoryId = 12; saved = c; })
            .ReturnsAsync((Category c) => c);

        var result = await _sut.Handle(new CreateCategoryCommand("  عصائر طبيعية  ", ParentCategoryId: 5), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be(12);
        saved!.Name.Should().Be("عصائر طبيعية");
        saved.ParentCategoryId.Should().Be(5);
        saved.CreatedBy.Should().Be(7);

        _categoryRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        _cacheMock.Verify(c => c.ClearCache(), Times.Once);
    }
}