using System.Linq.Expressions;
using Application.Features.Suppliers.Commands.UpdateSuppliers;
using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.Suppliers.Commands.UpdateSuppliers;

public class UpdateSupplierValidatorTests
{
    private readonly Mock<ISupplierRepository> _repoMock;
    private readonly UpdateSupplierValidator _validator;

    public UpdateSupplierValidatorTests()
    {
        _repoMock = new Mock<ISupplierRepository>();
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Supplier, bool>>>())).ReturnsAsync(false);
        _validator = new UpdateSupplierValidator(_repoMock.Object);
    }

    // يفحص نجاح التحقق عند تعديل مورد ببيانات صالحة والسماح ببقاء نفس الاسم/الهاتف لنفس المورد نفسه
    [Fact]
    public async Task ValidateAsync_WhenValidAndSameSupplierKeepsOwnNameAndPhone_ShouldBeValid()
    {
        var self = new Supplier { SupplierId = 10, Name = "شركة الخير", Phone = "777123456" };
        _repoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Supplier, bool>>>()))
            .ReturnsAsync((Expression<Func<Supplier, bool>> pred) => pred.Compile()(self));

        var result = await _validator.ValidateAsync(new UpdateSupplierCommand(10, "شركة الخير", "777123456", null, 1));
        result.IsValid.Should().BeTrue();
    }

    // يفحص رفض التعديل إذا كان الاسم أو الهاتف مسجلاً لمورد آخر مختلف (SupplierId != cmd.SupplierId)
    [Fact]
    public async Task ValidateAsync_WhenNameOrPhoneBelongsToAnotherSupplier_ShouldFail()
    {
        var other = new Supplier { SupplierId = 99, Name = "شركة الخير", Phone = "777123456" };
        _repoMock
            .Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Supplier, bool>>>()))
            .ReturnsAsync((Expression<Func<Supplier, bool>> pred) => pred.Compile()(other));

        var result = await _validator.ValidateAsync(new UpdateSupplierCommand(10, "شركة الخير", "777123456", null, 1));
        result.IsValid.Should().BeFalse();
    }

    // يفحص رفض التعديل عند إرسال اسم قصير أو هاتف غير صالح أو عملة غير صالحة
    [Fact]
    public async Task ValidateAsync_WhenFieldsAreInvalid_ShouldFail()
    {
        (await _validator.ValidateAsync(new UpdateSupplierCommand(10, "أب", null, null, 1))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new UpdateSupplierCommand(10, "شركة الخير", "12345", null, 1))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new UpdateSupplierCommand(10, "شركة الخير", null, null, 0))).IsValid.Should().BeFalse();
    }
}