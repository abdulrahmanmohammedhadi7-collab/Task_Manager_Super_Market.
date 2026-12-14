using Application.Features.TaxClass.Commands.UpdateTaxClass;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Constants;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.TaxClass.Commands.UpdateTaxClass;

public class UpdateTaxClassCommandHandlerTests
{
    private readonly FakeTaxClassRepository _taxRepo;
    private readonly FakeGenericRepository<Domain.Entities.TaxRateHistory> _rateRepo;
    private readonly Mock<ITaxCacheService> _taxCacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly UpdateTaxClassCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 21, 30, 0);

    public UpdateTaxClassCommandHandlerTests()
    {
        _taxRepo = new FakeTaxClassRepository();
        _rateRepo = new FakeGenericRepository<Domain.Entities.TaxRateHistory>();
        _taxCacheMock = new Mock<ITaxCacheService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);

        _sut = new UpdateTaxClassCommandHandler(
            _taxRepo, _rateRepo, _taxCacheMock.Object, _dateTimeMock.Object, _userMock.Object, _unitOfWorkMock.Object);
    }

    // يفحص حماية الفئات الأساسية (IsSystem) من تغيير اسمها، ورفض مخالفة قيود Exempt و Percentage (> 100%)
    [Fact]
    public async Task Handle_WhenRenamingSystemClassOrViolatingRateLogic_ShouldReturn400WithoutOpeningTransaction()
    {
        // 1) تغيير اسم فئة نظامية
        _taxRepo.SetData(new Domain.Entities.TaxClass { TaxClassId = 1, ClassName = "معفى", CalculationType = TaxCalculationTypes.Exempt, DefaultRate = 0m, IsSystem = true, IsActive = true });
        (await _sut.Handle(new UpdateTaxClassCommand(1, "اسم مختلف", 0m, null), CancellationToken.None)).ErrorMessage.Should().Contain("أساسية");

        // 2) نسبة غير صفرية لفئة معفاة
        (await _sut.Handle(new UpdateTaxClassCommand(1, "معفى", 5m, null), CancellationToken.None)).ErrorMessage.Should().Contain("EXEMPT");

        // 3) نسبة > 100% لفئة مئوية
        _taxRepo.SetData(new Domain.Entities.TaxClass { TaxClassId = 2, ClassName = "مئوية", CalculationType = TaxCalculationTypes.Percentage, DefaultRate = 15m, IsSystem = false, IsActive = true });
        (await _sut.Handle(new UpdateTaxClassCommand(2, "مئوية", 105m, null), CancellationToken.None)).ErrorMessage.Should().Contain("100%");

        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // يفحص عند تغير النسبة: إغلاق السجل القديم في TaxRateHistory وفتح سجل جديد واعتماد Commit ومسح كاش الضرائب
    [Fact]
    public async Task Handle_WhenRateChanges_ShouldCloseOldHistoryCreateNewCommitAndClearCache()
    {
        var taxClass = new Domain.Entities.TaxClass { TaxClassId = 2, ClassName = "قيمة مضافة", CalculationType = TaxCalculationTypes.Percentage, DefaultRate = 10m, IsSystem = false, IsActive = true };
        var oldRate = new Domain.Entities.TaxRateHistory { TaxClassId = 2, RatePercentage = 10m, EffectiveDate = _fixedNow.AddDays(-30), IsCurrent = true, IsActive = true };
        _taxRepo.SetData(taxClass);
        _rateRepo.SetData(oldRate);

        var result = await _sut.Handle(new UpdateTaxClassCommand(2, "  ضريبة جديدة  ", NewRate: 15m, Description: "  تعديل  "), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        taxClass.ClassName.Should().Be("ضريبة جديدة");
        taxClass.DefaultRate.Should().Be(15m);

        oldRate.IsCurrent.Should().BeFalse();
        oldRate.EndDate.Should().Be(_fixedNow);

        _rateRepo.AddedItems.Should().ContainSingle();
        _rateRepo.AddedItems[0].RatePercentage.Should().Be(15m);
        _rateRepo.AddedItems[0].IsCurrent.Should().BeTrue();
        _rateRepo.AddedItems[0].EndDate.Should().BeNull();

        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _taxCacheMock.Verify(c => c.ClearCache(), Times.Once);
    }

    // يفحص عدم لمس جدول TaxRateHistory إذا تم تعديل الوصف/الاسم فقط دون تغيير النسبة
    [Fact]
    public async Task Handle_WhenRateUnchanged_ShouldNotAddNewRateHistory()
    {
        var taxClass = new Domain.Entities.TaxClass { TaxClassId = 2, ClassName = "قيمة مضافة", CalculationType = TaxCalculationTypes.Percentage, DefaultRate = 15m, IsSystem = false, IsActive = true };
        _taxRepo.SetData(taxClass);

        var result = await _sut.Handle(new UpdateTaxClassCommand(2, "قيمة مضافة محدثة", NewRate: 15m, Description: "وصف جديد"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _rateRepo.AddedItems.Should().BeEmpty();
        _taxCacheMock.Verify(c => c.ClearCache(), Times.Once);
    }

    private class FakeTaxClassRepository : FakeGenericRepository<Domain.Entities.TaxClass>
    {
        public override Task<Domain.Entities.TaxClass?> GetByIdAsync(int id) =>
            Task.FromResult(Store.FirstOrDefault(t => t.TaxClassId == id));
    }
}