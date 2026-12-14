using Application.Features.Currencies.ExchangeRates.Commands.AddExchangeRate;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Application.UnitTests.Common;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Currencies.ExchangeRates.Commands.AddExchangeRate;

public class AddExchangeRateCommandHandlerTests
{
    private readonly FakeExchangeRateRepository _rateRepo;
    private readonly FakeGenericRepository<Currency> _currencyRepo;
    private readonly Mock<IExchangeRateCacheService> _cacheMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly AddExchangeRateCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 29, 14, 0, 0);

    public AddExchangeRateCommandHandlerTests()
    {
        _rateRepo = new FakeExchangeRateRepository();
        _currencyRepo = new FakeGenericRepository<Currency>(
            new Currency { CurrencyId = 1, CurrencyName = "ريال يمني", IsBase = true, IsActive = true },
            new Currency { CurrencyId = 3, CurrencyName = "ريال سعودي", IsBase = false, IsActive = true });
        _cacheMock = new Mock<IExchangeRateCacheService>();
        _userMock = new Mock<ICurrentUserService>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);

        _sut = new AddExchangeRateCommandHandler(
            _cacheMock.Object, _rateRepo, _currencyRepo, _userMock.Object, _dateTimeMock.Object, _unitOfWorkMock.Object);
    }

    // يفحص رفض الإضافة عند مستخدم غير صالح (401)، عملة غير موجودة (404)، عملة معطلة (400)، أو العملة الأساسية (400) دون فتح ترانزاكشن
    [Fact]
    public async Task Handle_WhenInvalidUserOrMissingInactiveOrBaseCurrency_ShouldFailWithoutOpeningTransaction()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new AddExchangeRateCommand(3, 140m), CancellationToken.None)).StatusCode.Should().Be(401);
        _userMock.Setup(u => u.UserId).Returns(7);

        (await _sut.Handle(new AddExchangeRateCommand(99, 140m), CancellationToken.None)).StatusCode.Should().Be(404);

        _currencyRepo.SetData(new Currency { CurrencyId = 3, CurrencyName = "سعودي", IsBase = false, IsActive = false });
        (await _sut.Handle(new AddExchangeRateCommand(3, 140m), CancellationToken.None)).StatusCode.Should().Be(400);

        _currencyRepo.SetData(new Currency { CurrencyId = 1, CurrencyName = "ريال يمني", IsBase = true, IsActive = true });
        var baseResult = await _sut.Handle(new AddExchangeRateCommand(1, 530m), CancellationToken.None);
        baseResult.IsSuccess.Should().BeFalse();
        baseResult.StatusCode.Should().Be(400);

        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
        _cacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص التراجع والرفض برمز 400 إذا كان سعر الصرف الجديد مطابقاً للسعر الحالي المسجل بالفعل
    [Fact]
    public async Task Handle_WhenNewRateMatchesCurrentRate_ShouldRollbackAndReturn400WithoutClearingCache()
    {
        var current = new ExchangeRate { RateId = 10, CurrencyId = 3, RateToLocal = 140m, IsCurrent = true, IsActive = true };
        _rateRepo.SetData(current);

        var result = await _sut.Handle(new AddExchangeRateCommand(3, 140m), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.ErrorMessage.Should().Contain("مطابق للسعر الحالي");
        current.IsCurrent.Should().BeTrue(); // لم يُلغَ!

        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
        _cacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    // يفحص إغلاق السعر الحالي السابق وإضافة السعر الجديد واعتماد Commit ومسح كاش أسعار الصرف فوراً وإرجاع 201
    [Fact]
    public async Task Handle_WhenValidNewRate_ShouldCloseOldRateAddNewCommitAndClearCache()
    {
        var oldRate = new ExchangeRate { RateId = 10, CurrencyId = 3, RateToLocal = 140m, IsCurrent = true, IsActive = true, EffectiveDate = _fixedNow.AddDays(-5) };
        _rateRepo.SetData(oldRate);
        _rateRepo.OnAdd = r => r.RateId = 11;

        var result = await _sut.Handle(new AddExchangeRateCommand(3, 142.5m), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        oldRate.EndDate.Should().Be(_fixedNow);
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be(11);

        oldRate.IsCurrent.Should().BeFalse();
        oldRate.LastModified.Should().Be(_fixedNow);
        oldRate.UserModified.Should().Be(7);

        _rateRepo.AddedItems.Should().ContainSingle();
        _rateRepo.AddedItems[0].CurrencyId.Should().Be(3);
        _rateRepo.AddedItems[0].RateToLocal.Should().Be(142.5m);
        _rateRepo.AddedItems[0].IsCurrent.Should().BeTrue();
        _rateRepo.AddedItems[0].EffectiveDate.Should().Be(_fixedNow);

        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _cacheMock.Verify(c => c.ClearCache(), Times.Once);
    }

    // يفحص عمل Rollback وإرجاع خطأ 500 وعدم مسح الكاش عند حدوث استثناء مفاجئ أثناء الحفظ
    [Fact]
    public async Task Handle_WhenExceptionOccurs_ShouldRollbackReturn500AndNotClearCache()
    {
        _unitOfWorkMock.Setup(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new Exception("DB Failure"));

        var result = await _sut.Handle(new AddExchangeRateCommand(3, 145m), CancellationToken.None);

        result.StatusCode.Should().Be(500);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(CancellationToken.None), Times.Once);
        _cacheMock.Verify(c => c.ClearCache(), Times.Never);
    }

    private class FakeExchangeRateRepository : FakeGenericRepository<ExchangeRate>, IExchangeRateRepository
    {
        public Task AddNewExchangeRateAsync(int currencyId, decimal newRate, int userId)
        {
            throw new NotImplementedException();
        }
    }
}