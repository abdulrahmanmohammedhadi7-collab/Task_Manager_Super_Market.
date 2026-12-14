using System.Linq.Expressions;
using Application.Features.OpeningBalances.Commands.CreateOpeningBalance;
using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.OpeningBalances.Commands.CreateOpeningBalance;

public class CreateOpeningBalanceValidatorTests
{
    private readonly Mock<IGenericRepository<OpeningBalance>> _repoMock;
    private readonly CreateOpeningBalanceValidator _validator;

    public CreateOpeningBalanceValidatorTests()
    {
        _repoMock = new Mock<IGenericRepository<OpeningBalance>>();
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<OpeningBalance, bool>>>())).ReturnsAsync(false);
        _validator = new CreateOpeningBalanceValidator(_repoMock.Object);
    }

    // يفحص نجاح التحقق لرصيد افتتاحي لعميل باليمني فقط، أو لمورد بأي عملة (يمني أو أجنبية)
    [Theory]
    [InlineData(null, 10, 1, 5_000)] // عميل باليمني
    [InlineData(20, null, 3, 1_500)] // مورد بالسعودي
    public async Task ValidateAsync_WhenValidXorTargetAndCurrency_ShouldBeValid(
        int? supplierId, int? customerId, int currencyId, decimal amount)
    {
        var cmd = new CreateOpeningBalanceCommand(supplierId, customerId, currencyId, amount);
        (await _validator.ValidateAsync(cmd)).IsValid.Should().BeTrue();
    }

    // يفحص تطبيق قيد XOR (منع تحديد عميل ومورد معاً أو تركهما فارغين) وقيد اقتصار أرصدة العملاء على اليمني (1) والتفرد في DB
    [Fact]
    public async Task ValidateAsync_WhenXorOrCustomerCurrencyOrDuplicateFails_ShouldFail()
    {
        // كلاهما null
        (await _validator.ValidateAsync(new CreateOpeningBalanceCommand(null, null, 1, 100m))).IsValid.Should().BeFalse();
        // كلاهما موجود
        (await _validator.ValidateAsync(new CreateOpeningBalanceCommand(20, 10, 1, 100m))).IsValid.Should().BeFalse();
        // عميل بعملة أجنبية (3)
        var custForeign = await _validator.ValidateAsync(new CreateOpeningBalanceCommand(null, 10, 3, 100m));
        custForeign.IsValid.Should().BeFalse();
        custForeign.Errors.Should().Contain(e => e.ErrorMessage.Contains("اليمني"));

        // مكرر في قاعدة البيانات
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<OpeningBalance, bool>>>())).ReturnsAsync(true);
        (await _validator.ValidateAsync(new CreateOpeningBalanceCommand(20, null, 1, 100m))).IsValid.Should().BeFalse();
    }
}