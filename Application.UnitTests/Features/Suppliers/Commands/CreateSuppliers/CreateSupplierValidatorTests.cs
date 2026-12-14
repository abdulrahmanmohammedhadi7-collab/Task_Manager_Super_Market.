using System.Linq.Expressions;
using Application.Features.Suppliers.Commands.CreateSuppliers;
using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Suppliers.Commands.CreateSuppliers;

public class CreateSupplierValidatorTests
{
    private readonly Mock<ISupplierRepository> _repoMock;
    private readonly CreateSupplierValidator _validator;

    public CreateSupplierValidatorTests()
    {
        _repoMock = new Mock<ISupplierRepository>();
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Supplier, bool>>>())).ReturnsAsync(false);
        _validator = new CreateSupplierValidator(_repoMock.Object);
    }

    // يفحص قبول أرقام الهواتف الصالحة: جوال يمني (9 أرقام يبدأ بـ 7)، أرضي يمني (8 أرقام يبدأ بـ 0)، خليجي/دولي مسموح، أو فارغ
    [Theory]
    [InlineData("777123456")]       // جوال يمني صالح
    [InlineData("01234567")]        // أرضي يمني صالح
    [InlineData("+967777123456")]   // دولي يمني صالح
    [InlineData("+966501234567")]   // دولي سعودي صالح
    [InlineData(null)]              // اختياري
    public async Task ValidateAsync_WhenValidPhonesAndData_ShouldBeValid(string? phone)
    {
        var cmd = new CreateSupplierCommand("شركة الألبان", phone, "ملاحظة", DefaultCurrencyId: 1);
        (await _validator.ValidateAsync(cmd)).IsValid.Should().BeTrue();
    }

    // يفحص رفض أرقام الهواتف غير الصالحة (طول خاطئ، حروف، مفتاح دولة غير خليجي، أو بدون مفتاح)
    [Theory]
    [InlineData("77712345")]        // 8 أرقام لجوال يمني
    [InlineData("0123456")]         // 7 أرقام لأرضي يمني
    [InlineData("+12025550199")]    // مفتاح دولة غير خليجي
    [InlineData("777abc456")]       // يحتوي حروفاً
    [InlineData("555123456")]       // بدون مفتاح يمني (لا يبدأ بـ 7 أو 0 أو +)
    public async Task ValidateAsync_WhenPhoneNumberIsInvalid_ShouldFailOnPhone(string invalidPhone)
    {
        var cmd = new CreateSupplierCommand("شركة الألبان", invalidPhone, null, 1);
        var result = await _validator.ValidateAsync(cmd);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateSupplierCommand.Phone));
    }

    // يفحص رفض اسم المورد غير الصالح أو العملة <= 0 أو الاسم/الهاتف المسجل مسبقاً في قاعدة البيانات
    [Fact]
    public async Task ValidateAsync_WhenNameCurrencyOrDuplicatesAreInvalid_ShouldFail()
    {
        (await _validator.ValidateAsync(new CreateSupplierCommand("أب", null, null, 1))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateSupplierCommand("مورد  أول", null, null, 1))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new CreateSupplierCommand("شركة الألبان", null, null, 0))).IsValid.Should().BeFalse();

        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Supplier, bool>>>())).ReturnsAsync(true);
        (await _validator.ValidateAsync(new CreateSupplierCommand("شركة الألبان", "777123456", null, 1))).IsValid.Should().BeFalse();
    }
}