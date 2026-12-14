using System.Linq.Expressions;
using Application.Features.FinancialAccounts.Commands.ReactivateAccount;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.FinancialAccounts.Commands.ReactivateAccount;

public class ReactivateFinancialAccountCommandHandlerTests
{
    private readonly Mock<IFinancialAccountRepository> _accountRepoMock;
    private readonly Mock<IGenericRepository<AccountType>> _typeRepoMock;
    private readonly Mock<IGenericRepository<Currency>> _currencyRepoMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly ReactivateFinancialAccountCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 29, 16, 30, 0);

    public ReactivateFinancialAccountCommandHandlerTests()
    {
        _accountRepoMock = new Mock<IFinancialAccountRepository>();
        _typeRepoMock = new Mock<IGenericRepository<AccountType>>();
        _currencyRepoMock = new Mock<IGenericRepository<Currency>>();
        _dateTimeMock = new Mock<IDateTimeProvider>();
        _userMock = new Mock<ICurrentUserService>();

        _dateTimeMock.Setup(d => d.Now).Returns(_fixedNow);
        _userMock.Setup(u => u.UserId).Returns(7);
        _typeRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<AccountType, bool>>>())).ReturnsAsync(true);
        _currencyRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Currency, bool>>>())).ReturnsAsync(true);

        _sut = new ReactivateFinancialAccountCommandHandler(
            _accountRepoMock.Object, _typeRepoMock.Object, _currencyRepoMock.Object, _dateTimeMock.Object, _userMock.Object);
    }

    // يفحص الرفض برمز 401/404/409 عند مستخدم غير صالح أو حساب غير موجود أو مفعّل بالفعل
    [Fact]
    public async Task Handle_WhenInvalidUserOrMissingOrAlreadyActive_ShouldReturnFailure()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new ReactivateFinancialAccountCommand(4), CancellationToken.None)).StatusCode.Should().Be(401);
        _userMock.Setup(u => u.UserId).Returns(7);

        _accountRepoMock.Setup(r => r.GetByIdAsync(4)).ReturnsAsync((FinancialAccount?)null);
        (await _sut.Handle(new ReactivateFinancialAccountCommand(4), CancellationToken.None)).StatusCode.Should().Be(404);

        _accountRepoMock.Setup(r => r.GetByIdAsync(4)).ReturnsAsync(new FinancialAccount { AccountId = 4, IsActive = true });
        (await _sut.Handle(new ReactivateFinancialAccountCommand(4), CancellationToken.None)).StatusCode.Should().Be(409);
    }

    // يفحص رفض التفعيل برمز 400 إذا كان نوع الحساب أو العملة المرتبطة به معطّلة
    [Fact]
    public async Task Handle_WhenTypeOrCurrencyIsInactive_ShouldReturn400WithoutSaving()
    {
        _accountRepoMock.Setup(r => r.GetByIdAsync(4)).ReturnsAsync(new FinancialAccount { AccountId = 4, AccountTypeId = 2, BaseCurrencyId = 1, IsActive = false });

        _typeRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<AccountType, bool>>>())).ReturnsAsync(false);
        (await _sut.Handle(new ReactivateFinancialAccountCommand(4), CancellationToken.None)).StatusCode.Should().Be(400);

        _typeRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<AccountType, bool>>>())).ReturnsAsync(true);
        _currencyRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Currency, bool>>>())).ReturnsAsync(false);
        (await _sut.Handle(new ReactivateFinancialAccountCommand(4), CancellationToken.None)).StatusCode.Should().Be(400);

        _accountRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص نجاح إعادة تفعيل الحساب المالي وتصفير بيانات التعطيل والحفظ
    [Fact]
    public async Task Handle_WhenValidInactiveAccount_ShouldReactivateResetFieldsAndSave()
    {
        var acc = new FinancialAccount
        {
            AccountId = 4,
            AccountTypeId = 2,
            BaseCurrencyId = 1,
            IsActive = false,
            DeactivatedByUserId = 1,
            DeactivatedDate = _fixedNow.AddDays(-3)
        };
        _accountRepoMock.Setup(r => r.GetByIdAsync(4)).ReturnsAsync(acc);

        var result = await _sut.Handle(new ReactivateFinancialAccountCommand(4), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        acc.IsActive.Should().BeTrue();
        acc.DeactivatedByUserId.Should().BeNull();
        acc.DeactivatedDate.Should().BeNull();
        acc.LastModified.Should().Be(_fixedNow);
        acc.UserModified.Should().Be(7);
        _accountRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}