using System.Linq.Expressions;
using Application.Features.FinancialAccounts.Commands.UpdateAccount;
using Application.Interfaces.Persistence;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.FinancialAccounts.Commands.UpdateAccount;

public class UpdateFinancialAccountValidatorTests
{
    private readonly Mock<IGenericRepository<FinancialAccount>> _repoMock;
    private readonly UpdateFinancialAccountValidator _validator;

    public UpdateFinancialAccountValidatorTests()
    {
        _repoMock = new Mock<IGenericRepository<FinancialAccount>>();
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<FinancialAccount, bool>>>())).ReturnsAsync(false);
        _validator = new UpdateFinancialAccountValidator(_repoMock.Object);
    }

    // يفحص نجاح التحقق عند تعديل حساب مالي مع السماح ببقاء نفس اسمه لنفس الحساب
    [Fact]
    public async Task ValidateAsync_WhenSameAccountKeepsOwnName_ShouldBeValid()
    {
        var self = new FinancialAccount { AccountId = 4, AccountName = "بنك الكريمي" };
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<FinancialAccount, bool>>>()))
            .ReturnsAsync((Expression<Func<FinancialAccount, bool>> pred) => pred.Compile()(self));

        var cmd = new UpdateFinancialAccountCommand(4, "بنك الكريمي", AccountTypeConsts.Bank, CurrencyConsts.YER);
        (await _validator.ValidateAsync(cmd)).IsValid.Should().BeTrue();
    }

    // يفحص رفض التعديل عند اسم مكرر لحساب آخر أو قيم غير صالحة
    [Fact]
    public async Task ValidateAsync_WhenDuplicateNameOrInvalidFields_ShouldFail()
    {
        (await _validator.ValidateAsync(new UpdateFinancialAccountCommand(0, "بنك", 2, 1))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new UpdateFinancialAccountCommand(4, "أب", 2, 1))).IsValid.Should().BeFalse();

        var other = new FinancialAccount { AccountId = 99, AccountName = "بنك الكريمي" };
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<FinancialAccount, bool>>>()))
            .ReturnsAsync((Expression<Func<FinancialAccount, bool>> pred) => pred.Compile()(other));
        (await _validator.ValidateAsync(new UpdateFinancialAccountCommand(4, "بنك الكريمي", 2, 1))).IsValid.Should().BeFalse();
    }
}