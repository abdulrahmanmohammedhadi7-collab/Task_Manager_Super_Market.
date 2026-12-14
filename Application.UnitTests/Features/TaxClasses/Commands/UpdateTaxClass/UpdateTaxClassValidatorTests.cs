using System.Linq.Expressions;
using Application.Features.TaxClass.Commands.UpdateTaxClass;
using Application.Interfaces.Persistence;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.TaxClass.Commands.UpdateTaxClass;

public class UpdateTaxClassValidatorTests
{
    private readonly Mock<IGenericRepository<Domain.Entities.TaxClass>> _repoMock;
    private readonly UpdateTaxClassValidator _validator;

    public UpdateTaxClassValidatorTests()
    {
        _repoMock = new Mock<IGenericRepository<Domain.Entities.TaxClass>>();
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Domain.Entities.TaxClass, bool>>>())).ReturnsAsync(false);
        _validator = new UpdateTaxClassValidator(_repoMock.Object);
    }

    // يفحص قبول تعديل فئة ضريبية صالحة مع السماح ببقاء نفس اسمها لنفس الفئة
    [Fact]
    public async Task ValidateAsync_WhenValid_ShouldBeValid()
    {
        var self = new Domain.Entities.TaxClass { TaxClassId = 5, ClassName = "ضريبة عامة" };
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Domain.Entities.TaxClass, bool>>>()))
            .ReturnsAsync((Expression<Func<Domain.Entities.TaxClass, bool>> pred) => pred.Compile()(self));

        var cmd = new UpdateTaxClassCommand(TaxClassId: 5, ClassName: "ضريبة عامة", NewRate: 15m, Description: null);
        (await _validator.ValidateAsync(cmd)).IsValid.Should().BeTrue();
    }

    // يفحص رفض النسبة السالبة أو المعرف <= 0 أو الاسم المكرر لفئة أخرى
    [Fact]
    public async Task ValidateAsync_WhenInvalidOrDuplicateName_ShouldFail()
    {
        (await _validator.ValidateAsync(new UpdateTaxClassCommand(TaxClassId: 0, ClassName: "ضريبة", NewRate: 15m, Description: null))).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(new UpdateTaxClassCommand(TaxClassId: 5, ClassName: "ضريبة", NewRate: -5m, Description: null))).IsValid.Should().BeFalse();

        var other = new Domain.Entities.TaxClass { TaxClassId = 99, ClassName = "ضريبة عامة" };
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Domain.Entities.TaxClass, bool>>>()))
            .ReturnsAsync((Expression<Func<Domain.Entities.TaxClass, bool>> pred) => pred.Compile()(other));
        (await _validator.ValidateAsync(new UpdateTaxClassCommand(TaxClassId: 5, ClassName: "ضريبة عامة", NewRate: 15m, Description: null))).IsValid.Should().BeFalse();
    }
}