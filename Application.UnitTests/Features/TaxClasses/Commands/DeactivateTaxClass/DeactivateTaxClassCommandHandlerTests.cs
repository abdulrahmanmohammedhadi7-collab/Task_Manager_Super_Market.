using System.Linq.Expressions;
using Application.Features.TaxClass.Commands.DeactivateTaxClass;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.TaxClass.Commands.DeactivateTaxClass;

public class DeactivateTaxClassCommandHandlerTests
{
    private readonly Mock<IGenericRepository<Domain.Entities.TaxClass>> _taxRepoMock;
    private readonly Mock<IProductRepository> _productRepoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<ITaxCacheService> _taxCacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly DeactivateTaxClassCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 22, 0, 0);

    public DeactivateTaxClassCommandHandlerTests()
    {
        _taxRepoMock = new Mock<IGenericRepository<Domain.Entities.TaxClass>>();
        _productRepoMock = new Mock<IProductRepository>();
        _userMock = new Mock<ICurrentUserService>();
        _taxCacheMock = new Mock<ITaxCacheService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(false);

        _sut = new DeactivateTaxClassCommandHandler(
            _taxRepoMock.Object, _productRepoMock.Object, _userMock.Object, _taxCacheMock.Object, _dateTimeMock.Object);
    }

    // يفحص الرفض برمز 401/404 وSuccessWithNote إذا كانت الفئة معطلة مسبقاً دون حفظ أو مسح الكاش
    [Fact]
    public async Task Handle_WhenInvalidUserOrMissingOrAlreadyInactive_ShouldReturnExpectedResult()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new DeactivateTaxClassCommand(2), CancellationToken.None)).StatusCode.Should().Be(401);
        _userMock.Setup(u => u.UserId).Returns(7);

        _taxRepoMock.Setup(r => r.GetByIdAsync(2)).ReturnsAsync((Domain.Entities.TaxClass?)null);
        (await _sut.Handle(new DeactivateTaxClassCommand(2), CancellationToken.None)).StatusCode.Should().Be(404);

        _taxRepoMock.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(new Domain.Entities.TaxClass { TaxClassId = 2, IsActive = false });
        var already = await _sut.Handle(new DeactivateTaxClassCommand(2), CancellationToken.None);
        already.IsSuccess.Should().BeTrue();
        already.WasAlreadyInRequestedState.Should().BeTrue();
        _taxRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
        _taxCacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص منع تعطيل فئة ضريبية أساسية (IsSystem = true) أو مستخدمة في منتجات نشطة
    [Fact]
    public async Task Handle_WhenSystemTaxClassOrUsedByActiveProduct_ShouldFailWithoutSavingOrClearingCache()
    {
        // System tax class
        _taxRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(new Domain.Entities.TaxClass { TaxClassId = 1, IsSystem = true, IsActive = true });
        (await _sut.Handle(new DeactivateTaxClassCommand(1), CancellationToken.None)).ErrorMessage.Should().Contain("أساسية");

        // Used by active product
        _taxRepoMock.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(new Domain.Entities.TaxClass { TaxClassId = 2, IsSystem = false, IsActive = true });
        _productRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Product, bool>>>())).ReturnsAsync(true);
        (await _sut.Handle(new DeactivateTaxClassCommand(2), CancellationToken.None)).ErrorMessage.Should().Contain("منتجات نشطة");

        _taxRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
        _taxCacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص نجاح تعطيل فئة ضريبية غير نظامية وغير مستخدمة وتحديث حقول التدقيق والحفظ ومسح الكاش
    [Fact]
    public async Task Handle_WhenValidTaxClass_ShouldDeactivateSaveAndClearCache()
    {
        var taxClass = new Domain.Entities.TaxClass { TaxClassId = 2, IsSystem = false, IsActive = true };
        _taxRepoMock.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(taxClass);

        var result = await _sut.Handle(new DeactivateTaxClassCommand(2), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        taxClass.IsActive.Should().BeFalse();
        taxClass.DeactivatedByUserId.Should().Be(7);
        taxClass.DeactivatedDate.Should().Be(_fixedNow);
        _taxRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        _taxCacheMock.Verify(c => c.ClearCache(), Times.Once);
    }
}