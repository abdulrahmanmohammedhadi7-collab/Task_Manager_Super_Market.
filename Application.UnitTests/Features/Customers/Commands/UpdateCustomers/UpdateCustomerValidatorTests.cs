using System.Linq.Expressions;
using Application.Features.Customers.Commands.UpdateCustomers;
using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Customers.Commands.UpdateCustomers;

public class UpdateCustomerValidatorTests
{
    private readonly Mock<ICustomerRepository> _repoMock;
    private readonly UpdateCustomerValidator _validator;

    public UpdateCustomerValidatorTests()
    {
        _repoMock = new Mock<ICustomerRepository>();
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Customer, bool>>>())).ReturnsAsync(false);
        _validator = new UpdateCustomerValidator(_repoMock.Object);
    }

    // يفحص نجاح التحقق عند تعديل عميل ببيانات صالحة مع السماح ببقاء نفس اسمه وهاتفه لنفس العميل
    [Fact]
    public async Task ValidateAsync_WhenSameCustomerKeepsOwnNameAndPhone_ShouldBeValid()
    {
        var self = new Customer { CustomerId = 10, Name = "سالم علي", Phone = "777123456" };
        _repoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Customer, bool>>>()))
            .ReturnsAsync((Expression<Func<Customer, bool>> pred) => pred.Compile()(self));

        var result = await _validator.ValidateAsync(new UpdateCustomerCommand(10, "سالم علي", "777123456", 20_000m));
        result.IsValid.Should().BeTrue();
    }

    // يفحص رفض التعديل إذا كان الاسم أو الهاتف مسجلاً لعميل آخر مختلف، أو كانت الحقول غير صالحة (بما فيها هاتف فارغ)
    [Fact]
    public async Task ValidateAsync_WhenDuplicateOnAnotherCustomerOrInvalidFields_ShouldFail()
    {
        (await _validator.ValidateAsync(new UpdateCustomerCommand(0, "سالم علي", "777123456", 0m))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new UpdateCustomerCommand(10, "سالم علي", "", 0m))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new UpdateCustomerCommand(10, "سالم علي", "777123456", -10m))).IsValid.Should().BeFalse();

        var other = new Customer { CustomerId = 99, Name = "سالم علي", Phone = "777123456" };
        _repoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Customer, bool>>>()))
            .ReturnsAsync((Expression<Func<Customer, bool>> pred) => pred.Compile()(other));

        (await _validator.ValidateAsync(new UpdateCustomerCommand(10, "سالم علي", "777123456", 0m))).IsValid.Should().BeFalse();
    }
}