using Application.Interfaces.Models;
using Domain.Constants;
using FluentAssertions;

namespace Application.UnitTests.Interfaces.Models
{

    public class FinancialRoutingHelperTests
    {
        [Theory]
        [InlineData(PaymentMethodConsts.Cash, AccountTypeConsts.Cash, true)]
        [InlineData(PaymentMethodConsts.Cash, AccountTypeConsts.Bank, false)]
        [InlineData(PaymentMethodConsts.Cash, AccountTypeConsts.Credit, false)]
        [InlineData(PaymentMethodConsts.Cash, AccountTypeConsts.Investment, false)]
        public void IsAccountCompatibleWithMethod_WhenCashMethod_ShouldAllowOnlyCashAccount(
            int methodId, int accountTypeId, bool expected)
        {
            // Act
            var result = FinancialRoutingHelper.IsAccountCompatibleWithMethod(methodId, accountTypeId);

            // Assert
            result.Should().Be(expected);
        }

        [Theory]
        [InlineData(PaymentMethodConsts.BankTransfer, AccountTypeConsts.Bank, true)]
        [InlineData(PaymentMethodConsts.BankTransfer, AccountTypeConsts.Cash, false)]
        [InlineData(PaymentMethodConsts.BankTransfer, AccountTypeConsts.Credit, false)]
        [InlineData(PaymentMethodConsts.BankTransfer, AccountTypeConsts.Investment, false)]
        public void IsAccountCompatibleWithMethod_WhenBankTransferMethod_ShouldAllowOnlyBankAccount(
            int methodId, int accountTypeId, bool expected)
        {
            // Act
            var result = FinancialRoutingHelper.IsAccountCompatibleWithMethod(methodId, accountTypeId);

            // Assert
            result.Should().Be(expected);
        }

        [Theory]
        [InlineData(PaymentMethodConsts.CreditCard, AccountTypeConsts.Bank, true)]
        [InlineData(PaymentMethodConsts.CreditCard, AccountTypeConsts.Credit, true)]
        [InlineData(PaymentMethodConsts.CreditCard, AccountTypeConsts.Cash, false)]
        [InlineData(PaymentMethodConsts.CreditCard, AccountTypeConsts.Investment, false)]
        public void IsAccountCompatibleWithMethod_WhenCreditCardMethod_ShouldAllowBankOrCreditAccount(
            int methodId, int accountTypeId, bool expected)
        {
            // Act
            var result = FinancialRoutingHelper.IsAccountCompatibleWithMethod(methodId, accountTypeId);

            // Assert
            result.Should().Be(expected);
        }

        [Theory]
        [InlineData(99, AccountTypeConsts.Cash, false)]
        [InlineData(99, AccountTypeConsts.Bank, true)]
        [InlineData(99, AccountTypeConsts.Credit, true)]
        [InlineData(99, AccountTypeConsts.Investment, true)]
        public void IsAccountCompatibleWithMethod_WhenFutureNonCashMethod_ShouldAllowAnyNonCashAccount(
            int methodId, int accountTypeId, bool expected)
        {
            // Act
            var result = FinancialRoutingHelper.IsAccountCompatibleWithMethod(methodId, accountTypeId);

            // Assert
            result.Should().Be(expected);
        }

        [Theory]
        [InlineData(0, AccountTypeConsts.Bank, false)]
        [InlineData(-1, AccountTypeConsts.Bank, false)]
        [InlineData(PaymentMethodConsts.Cash, 0, false)]
        public void IsAccountCompatibleWithMethod_WhenInvalidIds_ShouldReturnFalse(
            int methodId, int accountTypeId, bool expected)
        {
            var result = FinancialRoutingHelper.IsAccountCompatibleWithMethod(methodId, accountTypeId);
            result.Should().Be(expected);
        }
    }
}
