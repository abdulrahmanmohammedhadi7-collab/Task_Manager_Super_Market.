using Application.Features.TaxClass.Commands.ReactivateTaxClass;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.TaxClass.Commands.ReactivateTaxClass;

public class ReactivateTaxClassCommandHandlerTests
{
    private readonly Mock<IGenericRepository<Domain.Entities.TaxClass>> _taxRepoMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<ITaxCacheService> _taxCacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly ReactivateTaxClassCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 22, 30, 0);

    public ReactivateTaxClassCommandHandlerTests()
    {
        _taxRepoMock = new Mock<IGenericRepository<Domain.Entities.TaxClass>>();
        _userMock = new Mock<ICurrentUserService>();
        _taxCacheMock = new Mock<ITaxCacheService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);

        _sut = new ReactivateTaxClassCommandHandler(
            _taxRepoMock.Object, _userMock.Object, _taxCacheMock.Object, _dateTimeMock.Object);
    }

    // يفحص الرفض برمز 401/404 وSuccessWithNote إذا كانت الفئة مفعلة مسبقاً دون حفظ أو مسح الكاش
    [Fact]
    public async Task Handle_WhenInvalidUserOrMissingOrAlreadyActive_ShouldReturnExpectedResult()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new ReactivateTaxClassCommand(2), CancellationToken.None)).StatusCode.Should().Be(401);
        _userMock.Setup(u => u.UserId).Returns(7);

        _taxRepoMock.Setup(r => r.GetByIdAsync(2)).ReturnsAsync((Domain.Entities.TaxClass?)null);
        (await _sut.Handle(new ReactivateTaxClassCommand(2), CancellationToken.None)).StatusCode.Should().Be(404);

        _taxRepoMock.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(new Domain.Entities.TaxClass { TaxClassId = 2, IsActive = true });
        var already = await _sut.Handle(new ReactivateTaxClassCommand(2), CancellationToken.None);
        already.IsSuccess.Should().BeTrue();
        already.WasAlreadyInRequestedState.Should().BeTrue();
        _taxRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
        _taxCacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص نجاح إعادة تفعيل فئة ضريبية معطلة وتصفير حقول التعطيل والحفظ ومسح الكاش
    [Fact]
    public async Task Handle_WhenInactiveTaxClass_ShouldReactivateResetFieldsSaveAndClearCache()
    {
        var taxClass = new Domain.Entities.TaxClass
        {
            TaxClassId = 2,
            IsActive = false,
            DeactivatedByUserId = 3,
            DeactivatedDate = _fixedNow.AddDays(-5)
        };
        _taxRepoMock.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(taxClass);

        var result = await _sut.Handle(new ReactivateTaxClassCommand(2), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        taxClass.IsActive.Should().BeTrue();
        taxClass.DeactivatedByUserId.Should().BeNull();
        taxClass.DeactivatedDate.Should().BeNull();
        taxClass.LastModified.Should().Be(_fixedNow);
        taxClass.UserModified.Should().Be(7);

        _taxRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        _taxCacheMock.Verify(c => c.ClearCache(), Times.Once);
    }
}