using Application.Features.TaxClasses.Commands.CreateTaxClass;
using Application.Features.TaxClassws.Commands.CreateTaxClass;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Constants;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.TaxClasses.Commands.CreateTaxClass;

public class CreateTaxClassCommandHandlerTests
{
    private readonly FakeGenericRepository<Domain.Entities.TaxClass> _taxRepo;
    private readonly FakeGenericRepository<Domain.Entities.TaxRateHistory> _rateRepo;
    private readonly Mock<ITaxCacheService> _taxCacheMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly CreateTaxClassCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 28, 21, 0, 0);

    public CreateTaxClassCommandHandlerTests()
    {
        _taxRepo = new FakeGenericRepository<Domain.Entities.TaxClass>();
        _rateRepo = new FakeGenericRepository<Domain.Entities.TaxRateHistory>();
        _taxCacheMock = new Mock<ITaxCacheService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        _sut = new CreateTaxClassCommandHandler(
            _taxRepo, _rateRepo, _taxCacheMock.Object, _dateTimeMock.Object, _userMock.Object, _unitOfWorkMock.Object);
    }

    // يفحص رفض الإنشاء برمز 401 إذا كان معرف المستخدم صفراً أو سالباً دون مسح الكاش
    [Fact]
    public async Task Handle_WhenUserIdIsInvalid_ShouldReturn401Failure()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        var cmd = new CreateTaxClassCommand(ClassName: "ضريبة عامة", CalculationType: TaxCalculationTypes.Percentage, DefaultRate: 15m, Description: null);

        (await _sut.Handle(cmd, CancellationToken.None)).StatusCode.Should().Be(401);
        _taxCacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص إنشاء الفئة الضريبية + السجل الأول في TaxRateHistory واعتماد Commit ومسح كاش الضرائب وإرجاع 201
    [Fact]
    public async Task Handle_WhenValidRequest_ShouldCreateTaxClassAndInitialRateHistoryCommitAndClearCache()
    {
        _taxRepo.OnAdd = t => t.TaxClassId = 12;
        var cmd = new CreateTaxClassCommand(ClassName: "  ضريبة القيمة المضافة  ", CalculationType: "percentage", DefaultRate: 15m, Description: "  وصف  ");

        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be(12);

        _taxRepo.AddedItems.Should().ContainSingle();
        _taxRepo.AddedItems[0].ClassName.Should().Be("ضريبة القيمة المضافة");
        _taxRepo.AddedItems[0].CalculationType.Should().Be("PERCENTAGE");
        _taxRepo.AddedItems[0].IsSystem.Should().BeFalse();

        _rateRepo.AddedItems.Should().ContainSingle();
        _rateRepo.AddedItems[0].TaxClassId.Should().Be(12);
        _rateRepo.AddedItems[0].RatePercentage.Should().Be(15m);
        _rateRepo.AddedItems[0].IsCurrent.Should().BeTrue();
        _rateRepo.AddedItems[0].EndDate.Should().BeNull();

        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _taxCacheMock.Verify(c => c.ClearCache(), Times.Once);
    }

    // يفحص عمل Rollback وإرجاع 500 وعدم مسح الكاش عند حدوث استثناء
    [Fact]
    public async Task Handle_WhenExceptionOccurs_ShouldRollbackReturn500AndNotClearCache()
    {
        _unitOfWorkMock.Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new Exception("SQL Error"));
        var cmd = new CreateTaxClassCommand(ClassName: "ضريبة عامة", CalculationType: TaxCalculationTypes.Percentage, DefaultRate: 15m, Description: null);

        var result = await _sut.Handle(cmd, CancellationToken.None);

        result.StatusCode.Should().Be(500);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
        _taxCacheMock.Verify(c => c.ClearCache(), Times.Never);
    }
}