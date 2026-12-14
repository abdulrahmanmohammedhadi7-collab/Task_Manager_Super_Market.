using Application.Features.Categories.Commands.DeactivateCategory;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Categories.Commands.DeactivateCategory;

public class DeactivateCategoryHandlerTests
{
    private readonly Mock<ICategoryRepository> _categoryRepoMock;
    private readonly Mock<IProductRepository> _productRepoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<ICategoryCacheService> _cacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;

    private readonly DeactivateCategoryHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 11, 0, 0);

    public DeactivateCategoryHandlerTests()
    {
        _categoryRepoMock = new Mock<ICategoryRepository>();
        _productRepoMock = new Mock<IProductRepository>();
        _userMock = new Mock<ICurrentUserService>();
        _cacheMock = new Mock<ICategoryCacheService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _productRepoMock.Setup(r => r.HasActiveProductsInCategoryAsync(It.IsAny<List<int>>())).ReturnsAsync(false);
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        _sut = new DeactivateCategoryHandler(
            _categoryRepoMock.Object,
            _productRepoMock.Object,
            _userMock.Object,
            _cacheMock.Object,
            _dateTimeMock.Object,
            _unitOfWorkMock.Object);
    }

    // يفحص رفض التعطيل برمز 401 إذا كان معرف المستخدم غير صالح، و404 إذا لم يوجد القسم، وSuccessWithNote إذا كان معطلاً مسبقاً
    [Fact]
    public async Task Handle_WhenUserInvalidOrCategoryMissingOrAlreadyInactive_ShouldReturnExpectedResult()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new DeactivateCategoryCommand(1), CancellationToken.None)).StatusCode.Should().Be(401);

        _userMock.Setup(u => u.UserId).Returns(7);
        _categoryRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync((Category?)null);
        (await _sut.Handle(new DeactivateCategoryCommand(1), CancellationToken.None)).StatusCode.Should().Be(404);

        _categoryRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(new Category { CategoryId = 1, IsActive = false });
        var already = await _sut.Handle(new DeactivateCategoryCommand(1), CancellationToken.None);
        already.IsSuccess.Should().BeTrue();
        already.WasAlreadyInRequestedState.Should().BeTrue();
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص منع تعطيل القسم إذا وُجد أي منتج نشط فيه أو في أي من فروعه دون حفظ أو مسح الكاش
    [Fact]
    public async Task Handle_WhenAnyDescendantHasActiveProducts_ShouldReturnFailureWithoutSaving()
    {
        _categoryRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(new Category { CategoryId = 1, IsActive = true });
        _categoryRepoMock.Setup(r => r.GetAllDescendantCategoryIdsAsync(1)).ReturnsAsync(new List<int> { 1, 2, 3 });
        _productRepoMock.Setup(r => r.HasActiveProductsInCategoryAsync(It.IsAny<List<int>>())).ReturnsAsync(true);

        var result = await _sut.Handle(new DeactivateCategoryCommand(1), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("منتجات نشطة");
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _cacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص التعطيل المتسلسل للقسم وكل فروعه الفعالة فقط (مع عدم لمس الفرع المعطّل سابقاً) والحفظ ومسح الكاش
    [Fact]
    public async Task Handle_WhenTreeHasNoActiveProducts_ShouldDeactivateAllActiveDescendantsOnlyAndClearCache()
    {
        var oldDeactivatedDate = _fixedNow.AddDays(-10);
        var root = new Category { CategoryId = 1, IsActive = true };
        var activeChild = new Category { CategoryId = 2, IsActive = true };
        var alreadyInactiveChild = new Category { CategoryId = 3, IsActive = false, DeactivatedDate = oldDeactivatedDate };

        var ids = new List<int> { 1, 2, 3 };
        _categoryRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(root);
        _categoryRepoMock.Setup(r => r.GetAllDescendantCategoryIdsAsync(1)).ReturnsAsync(ids);
        _categoryRepoMock.Setup(r => r.GetCategoriesByIdsAsync(ids, true)).ReturnsAsync(new List<Category> { root, activeChild, alreadyInactiveChild });

        var result = await _sut.Handle(new DeactivateCategoryCommand(1), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        root.IsActive.Should().BeFalse();
        root.DeactivatedDate.Should().Be(_fixedNow);
        activeChild.IsActive.Should().BeFalse();
        activeChild.DeactivatedByUserId.Should().Be(7);
        alreadyInactiveChild.DeactivatedDate.Should().Be(oldDeactivatedDate); // لم يُلمس!

        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _cacheMock.Verify(c => c.ClearCache(), Times.Once);
    }
}