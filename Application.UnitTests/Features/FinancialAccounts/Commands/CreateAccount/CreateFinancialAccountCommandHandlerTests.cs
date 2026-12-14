using System.Linq.Expressions;
using Application.Features.FinancialAccounts.Commands.CreateAccount;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.FinancialAccounts.Commands.CreateAccount;

public class CreateFinancialAccountCommandHandlerTests
{
    private readonly Mock<IFinancialAccountRepository> _accountRepoMock;
    private readonly Mock<IGenericRepository<AccountType>> _typeRepoMock;
    private readonly Mock<IGenericRepository<Currency>> _currencyRepoMock;
    private readonly Mock<IDateTimeProvider> _dateTimeMock;
    private readonly Mock<ICurrentUserService> _userMock;
    private readonly CreateFinancialAccountCommandHandler _sut;

    private readonly DateTime _fixedNow = new(2026, 3, 29, 15, 0, 0);

    public CreateFinancialAccountCommandHandlerTests()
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

        _sut = new CreateFinancialAccountCommandHandler(
            _accountRepoMock.Object, _typeRepoMock.Object, _currencyRepoMock.Object, _dateTimeMock.Object, _userMock.Object);
    }

    // يفحص الرفض برمز 401 للمستخدم غير الصالح و400 إذا كان نوع الحساب أو العملة غير موجود أو معطلاً
    [Fact]
    public async Task Handle_WhenInvalidUserOrInactiveTypeOrCurrency_ShouldFailWithoutSaving()
    {
        _userMock.Setup(u => u.UserId).Returns(0);
        (await _sut.Handle(new CreateFinancialAccountCommand("بنك الكريمي", AccountTypeConsts.Bank, 1), CancellationToken.None)).StatusCode.Should().Be(401);
        _userMock.Setup(u => u.UserId).Returns(7);

        _typeRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<AccountType, bool>>>())).ReturnsAsync(false);
        (await _sut.Handle(new CreateFinancialAccountCommand("بنك الكريمي", AccountTypeConsts.Bank, 1), CancellationToken.None)).StatusCode.Should().Be(400);
        _typeRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<AccountType, bool>>>())).ReturnsAsync(true);

        _currencyRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Currency, bool>>>())).ReturnsAsync(false);
        (await _sut.Handle(new CreateFinancialAccountCommand("بنك الكريمي", AccountTypeConsts.Bank, 1), CancellationToken.None)).StatusCode.Should().Be(400);

        _accountRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    // يفحص إنشاء الحساب المالي بنجاح (IsSystem = false) وقص مسافات الاسم والحفظ برمز 201
    [Fact]
    public async Task Handle_WhenValidRequest_ShouldCreateNonSystemAccountAndReturn201()
    {
        FinancialAccount? saved = null;
        _accountRepoMock
            .Setup(r => r.AddAsync(It.IsAny<FinancialAccount>()))
            .Callback<FinancialAccount>(a => { a.AccountId = 10; saved = a; })
            .ReturnsAsync((FinancialAccount a) => a);

        var result = await _sut.Handle(new CreateFinancialAccountCommand("  بنك الكريمي  ", AccountTypeConsts.Bank, 1), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        result.Data.Should().Be(10);
        saved!.AccountName.Should().Be("بنك الكريمي");
        saved.IsSystem.Should().BeFalse();
        saved.IsActive.Should().BeTrue();
        saved.CreatedBy.Should().Be(7);
        saved.CreatedAt.Should().Be(_fixedNow);
        _accountRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}