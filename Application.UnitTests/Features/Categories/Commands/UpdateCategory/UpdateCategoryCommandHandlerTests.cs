using System.Linq.Expressions;
using Application.DTOs.Categories;
using Application.Features.Categories.Commands.UpdateCategory;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Categories.Commands.UpdateCategory;

public class UpdateCategoryCommandHandlerTests
{
    private readonly FakeCategoryRepository _categoryRepo;
    private readonly Mock<IProductRepository> _productRepoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<ICategoryCacheService> _cacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;

    private readonly UpdateCategoryCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 10, 0, 0);

    public UpdateCategoryCommandHandlerTests()
    {
        _categoryRepo = new FakeCategoryRepository();
        _productRepoMock = new Mock<IProductRepository>();
        _userMock = new Mock<ICurrentUserService>();
        _cacheMock = new Mock<ICategoryCacheService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(false);

        _sut = new UpdateCategoryCommandHandler(
            _categoryRepo,
            _userMock.Object,
            _cacheMock.Object,
            _dateTimeMock.Object,
            _productRepoMock.Object);
    }

    // يفحص رفض التعديل برمز 401 إذا كان معرف المستخدم غير صالح، و404 إذا لم يوجد القسم، و400 إذا كان معطلاً
    [Fact]
    public async Task Handle_WhenUserInvalidOrCategoryMissingOrInactive_ShouldFail()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new UpdateCategoryCommand(1, "قسم", null), CancellationToken.None)).StatusCode.Should().Be(401);

        _userMock.Setup(u => u.UserId).Returns(7);
        (await _sut.Handle(new UpdateCategoryCommand(99, "قسم", null), CancellationToken.None)).StatusCode.Should().Be(404);

        _categoryRepo.SetData(new Category { CategoryId = 1, Name = "قديم", IsActive = false });
        (await _sut.Handle(new UpdateCategoryCommand(1, "جديد", null), CancellationToken.None)).IsSuccess.Should().BeFalse();
    }

    // يفحص خوارزمية منع الحلقة الدائرية متعددة المستويات (A -> B -> C ثم محاولة نقل A تحت C!)
    [Fact]
    public async Task Handle_WhenMovingCategoryUnderItsOwnDescendant_ShouldDetectCycleAndReturn400()
    {
        // شجرة: 1 (جد) -> 2 (أب) -> 3 (حفيد). نحاول جعل أب 1 هو 3!
        _categoryRepo.SetData(
            new Category { CategoryId = 1, Name = "أغذية", ParentCategoryId = null, IsActive = true },
            new Category { CategoryId = 2, Name = "ألبان", ParentCategoryId = 1, IsActive = true },
            new Category { CategoryId = 3, Name = "أجبان", ParentCategoryId = 2, IsActive = true });

        var result = await _sut.Handle(new UpdateCategoryCommand(CategoryId: 1, Name: "أغذية", ParentCategoryId: 3), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("حلقة دائرية");
        _categoryRepo.SaveChangesCallCount.Should().Be(0);
        _cacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص منع نقل قسم تحت أب جديد معطّل (400) أو يحتوي على منتجات نشطة (409)
    [Fact]
    public async Task Handle_WhenNewParentIsInactiveOrHasActiveProducts_ShouldReturn400Or409()
    {
        _categoryRepo.SetData(
            new Category { CategoryId = 1, Name = "قسم1", ParentCategoryId = null, IsActive = true },
            new Category { CategoryId = 2, Name = "أب معطل", ParentCategoryId = null, IsActive = false },
            new Category { CategoryId = 3, Name = "أب بمنتجات", ParentCategoryId = null, IsActive = true });

        // أب معطل -> 400
        (await _sut.Handle(new UpdateCategoryCommand(1, "قسم1", ParentCategoryId: 2), CancellationToken.None)).StatusCode.Should().Be(400);

        // أب يحتوي على منتجات نشطة -> 409
        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(true);
        (await _sut.Handle(new UpdateCategoryCommand(1, "قسم1", ParentCategoryId: 3), CancellationToken.None)).StatusCode.Should().Be(409);
    }

    // يفحص نجاح نقل القسم تحت أب صالح فارغ من المنتجات وتحديث الاسم والبيانات ومسح الكاش
    [Fact]
    public async Task Handle_WhenValidMoveToActiveEmptyParent_ShouldUpdateSaveAndClearCache()
    {
        var cat1 = new Category { CategoryId = 1, Name = "أجبان", ParentCategoryId = null, IsActive = true };
        var cat2 = new Category { CategoryId = 2, Name = "ألبان", ParentCategoryId = null, IsActive = true };
        _categoryRepo.SetData(cat1, cat2);

        var result = await _sut.Handle(new UpdateCategoryCommand(1, "  أجبان طازجة  ", ParentCategoryId: 2), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(200);
        cat1.Name.Should().Be("أجبان طازجة");
        cat1.ParentCategoryId.Should().Be(2);
        cat1.LastModified.Should().Be(_fixedNow);
        cat1.UserModified.Should().Be(7);

        _categoryRepo.SaveChangesCallCount.Should().Be(1);
        _cacheMock.Verify(c => c.ClearCache(), Times.Once);
    }

    private class FakeCategoryRepository : FakeGenericRepository<Category>, ICategoryRepository
    {
        public Task<List<int>> GetAllDescendantCategoryIdsAsync(int categoryId)
        {
            throw new NotImplementedException();
        }

        public override Task<Category?> GetByIdAsync(int id) =>
            Task.FromResult(Store.FirstOrDefault(c => c.CategoryId == id));

        public Task<List<Category>> GetCategoriesByIdsAsync(List<int> ids, bool trackChanges = false)
        {
            throw new NotImplementedException();
        }

        public Task<IReadOnlyList<CategoryTreeDto>> GetCategoryTreeAsync()
        {
            throw new NotImplementedException();
        }

        public Task<IReadOnlyList<CategorySummaryDto>> GetLeafCategoriesAsync()
        {
            throw new NotImplementedException();
        }
    }
}