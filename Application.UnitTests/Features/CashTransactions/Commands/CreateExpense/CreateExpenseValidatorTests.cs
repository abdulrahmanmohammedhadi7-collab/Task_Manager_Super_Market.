using System.Linq.Expressions;
using Application.Features.CashTransactions.Commands.CreateExpense;
using Application.Interfaces.Persistence;
using Domain.Constants;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.CashTransactions.Commands.CreateExpense;

public class CreateExpenseValidatorTests
{
    private readonly Mock<IGenericRepository<CashTransaction>> _cashRepoMock;
    private readonly CreateExpenseValidator _validator;

    public CreateExpenseValidatorTests()
    {
        _cashRepoMock = new Mock<IGenericRepository<CashTransaction>>();
        _cashRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>())).ReturnsAsync(false);
        _validator = new CreateExpenseValidator(_cashRepoMock.Object);
    }

    // يفحص نجاح التحقق عند إرسال بيانات مصروف صالحة
    [Fact]
    public async Task ValidateAsync_WhenCommandIsValid_ShouldBeValid()
    {
        (await _validator.ValidateAsync(CreateValidCommand())).IsValid.Should().BeTrue();
    }

    // يفحص رفض المصروف عند إرسال قيم غير صالحة (فئة، حساب، مبلغ، وردية = 0، سعر صرف لليمني != 1، أو مرجع مكرر)
    [Fact]
    public async Task ValidateAsync_WhenFieldsOrDuplicateReferenceAreInvalid_ShouldFail()
    {
        (await _validator.ValidateAsync(CreateValidCommand() with { ExpenseCategoryId = 0 })).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(CreateValidCommand() with { OriginalAmount = 0m })).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(CreateValidCommand() with { PeriodId = 0 })).Errors.Should().Contain(e => e.PropertyName == nameof(CreateExpenseCommand.PeriodId));
        (await _validator.ValidateAsync(CreateValidCommand() with { CurrencyId = CurrencyConsts.YER, ExchangeRate = 530m })).IsValid.Should().BeFalse();

        _cashRepoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<CashTransaction, bool>>>())).ReturnsAsync(true);
        (await _validator.ValidateAsync(CreateValidCommand() with { ReferenceNumber = "TR-10" })).IsValid.Should().BeFalse();
    }

    private static CreateExpenseCommand CreateValidCommand() =>
        new(
            ExpenseCategoryId: 1,
            AccountId: 3,
            MethodId: PaymentMethodConsts.Cash,
            CurrencyId: CurrencyConsts.YER,
            OriginalAmount: 5_000m,
            ExchangeRate: 1m,
            PeriodId: null,
            ReferenceNumber: null,
            Notes: "فاتورة كهرباء");
}