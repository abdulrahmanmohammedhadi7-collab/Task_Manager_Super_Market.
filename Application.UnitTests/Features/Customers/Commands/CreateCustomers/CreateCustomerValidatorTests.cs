using System.Linq.Expressions;
using Application.Features.Customers.Commands.CreateCustomers;
using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Customers.Commands.CreateCustomers;

public class CreateCustomerValidatorTests
{
    private readonly Mock<ICustomerRepository> _repoMock;
    private readonly CreateCustomerValidator _validator;

    public CreateCustomerValidatorTests()
    {
        _repoMock = new Mock<ICustomerRepository>();
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Customer, bool>>>())).ReturnsAsync(false);
        _validator = new CreateCustomerValidator(_repoMock.Object);
    }

    // يفحص نجاح التحقق عند إرسال عميل صالح بأرقام هواتف يمنية وخليجية صحيحة وحد ائتماني 0 أو موجب
    [Theory]
    [InlineData("أحمد محمد", "777123456", 0)]
    [InlineData("أحمد محمد", "01234567", 50000)]
    [InlineData("أحمد محمد", "+967777123456", 10000)]
    public async Task ValidateAsync_WhenCommandIsValid_ShouldBeValid(string name, string phone, decimal creditLimit)
    {
        var result = await _validator.ValidateAsync(new CreateCustomerCommand(name, phone, creditLimit));
        result.IsValid.Should().BeTrue();
    }

    // يفحص رفض الهاتف الفارغ أو غير الصالح (اختبار مباشر لإصلاح خطأ .When الذي كان يلغي .NotEmpty!)
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("77712345")]     // ناقص رقم
    [InlineData("+12025550199")] // كود دولة غير خليجي
    public async Task ValidateAsync_WhenPhoneIsEmptyOrInvalid_ShouldFailOnPhone(string invalidPhone)
    {
        var result = await _validator.ValidateAsync(new CreateCustomerCommand("أحمد محمد", invalidPhone, 0m));
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateCustomerCommand.Phone));
    }

    // يفحص رفض الاسم القصير أو المسافات المزدوجة أو الحد الائتماني السالب أو الاسم/الهاتف المكرر في قاعدة البيانات
    [Fact]
    public async Task ValidateAsync_WhenNameCreditLimitOrDuplicateIsInvalid_ShouldFail()
    {
        (await _validator.ValidateAsync(new CreateCustomerCommand("أب", "777123456", 0m))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateCustomerCommand("أحمد  محمد", "777123456", 0m))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateCustomerCommand("أحمد محمد", "777123456", -100m))).IsValid.Should().BeFalse();

        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Customer, bool>>>())).ReturnsAsync(true);
        (await _validator.ValidateAsync(new CreateCustomerCommand("أحمد محمد", "777123456", 0m))).IsValid.Should().BeFalse();
    }
}