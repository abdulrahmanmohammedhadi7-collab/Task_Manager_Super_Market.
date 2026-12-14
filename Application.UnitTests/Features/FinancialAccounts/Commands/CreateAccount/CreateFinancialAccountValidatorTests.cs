using System.Linq.Expressions;
using Application.Features.FinancialAccounts.Commands.CreateAccount;
using Application.Interfaces.Persistence;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.FinancialAccounts.Commands.CreateAccount;

public class CreateFinancialAccountValidatorTests
{
    private readonly Mock<IGenericRepository<FinancialAccount>> _repoMock;
    private readonly CreateFinancialAccountValidator _validator;

    public CreateFinancialAccountValidatorTests()
    {
        _repoMock = new Mock<IGenericRepository<FinancialAccount>>();
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<FinancialAccount, bool>>>())).ReturnsAsync(false);
        _validator = new CreateFinancialAccountValidator(_repoMock.Object);
    }

    // يفحص نجاح التحقق عند إرسال بيانات حساب مالي صالحة
    [Fact]
    public async Task ValidateAsync_WhenCommandIsValid_ShouldBeValid()
    {
        var cmd = new CreateFinancialAccountCommand("بنك التضامن", AccountTypeConsts.Bank, CurrencyConsts.YER);
        (await _validator.ValidateAsync(cmd)).IsValid.Should().BeTrue();
    }

    // يفحص رفض الأمر عند اسم قصير أو مسافات مزدوجة أو نوع/عملة <= 0 أو اسم مكرر في قاعدة البيانات
    [Fact]
    public async Task ValidateAsync_WhenInvalidOrDuplicateName_ShouldFail()
    {
        (await _validator.ValidateAsync(new CreateFinancialAccountCommand("أب", 2, 1))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateFinancialAccountCommand("بنك  التضامن", 2, 1))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateFinancialAccountCommand("بنك التضامن", 0, 1))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateFinancialAccountCommand("بنك التضامن", 2, 0))).IsValid.Should().BeFalse();

        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<FinancialAccount, bool>>>())).ReturnsAsync(true);
        (await _validator.ValidateAsync(new CreateFinancialAccountCommand("بنك التضامن", 2, 1))).IsValid.Should().BeFalse();
    }
}