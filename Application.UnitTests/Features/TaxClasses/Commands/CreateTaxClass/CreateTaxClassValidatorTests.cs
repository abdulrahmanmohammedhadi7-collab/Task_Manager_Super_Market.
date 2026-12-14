using System.Linq.Expressions;
using Application.Features.TaxClasses.Commands.CreateTaxClass;
using Application.Features.TaxClassws.Commands.CreateTaxClass;
using Application.Interfaces.Persistence;
using Domain.Constants;
using FluentAssertions;
using Moq;

namespace Application.UnitTests.Features.TaxClasses.Commands.CreateTaxClass;

public class CreateTaxClassValidatorTests
{
    private readonly Mock<IGenericRepository<Domain.Entities.TaxClass>> _repoMock;
    private readonly CreateTaxClassValidator _validator;

    public CreateTaxClassValidatorTests()
    {
        _repoMock = new Mock<IGenericRepository<Domain.Entities.TaxClass>>();
        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Domain.Entities.TaxClass, bool>>>())).ReturnsAsync(false);
        _validator = new CreateTaxClassValidator(_repoMock.Object);
    }

    // يفحص نجاح التحقق للفئات الضريبية الصالحة (نسبة مئوية، ثابتة، معفاة بنسبة 0)
    [Theory]
    [InlineData("ضريبة قيمة مضافة", TaxCalculationTypes.Percentage, 15)]
    [InlineData("رسم ثابت للوحدة", TaxCalculationTypes.Fixed, 50)]
    [InlineData("سلع معفاة تماماً", TaxCalculationTypes.Exempt, 0)]
    public async Task ValidateAsync_WhenCommandIsValid_ShouldBeValid(string name, string type, decimal rate)
    {
        var cmd = new CreateTaxClassCommand(ClassName: name, CalculationType: type, DefaultRate: rate, Description: null);
        (await _validator.ValidateAsync(cmd)).IsValid.Should().BeTrue();
    }

    // يفحص رفض الفئة المعفاة بنسبة != 0، ورفض النسبة المئوية > 100%، ورفض نوع حساب غير معروف، والاسم المكرر
    [Fact]
    public async Task ValidateAsync_WhenRateLogicOrTypeOrDuplicateNameInvalid_ShouldFail()
    {
        var exemptWithRate = new CreateTaxClassCommand(ClassName: "معفاة", CalculationType: TaxCalculationTypes.Exempt, DefaultRate: 5m, Description: null);
        var percentOver100 = new CreateTaxClassCommand(ClassName: "مئوية", CalculationType: TaxCalculationTypes.Percentage, DefaultRate: 120m, Description: null);
        var unknownType = new CreateTaxClassCommand(ClassName: "أخرى", CalculationType: "INVALID", DefaultRate: 5m, Description: null);

        (await _validator.ValidateAsync(exemptWithRate)).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(percentOver100)).IsValid.Should().BeFalse();
        (await _validator.ValidateAsync(unknownType)).IsValid.Should().BeFalse();

        _repoMock.Setup(r => r.AnyAsync(It.IsAny<Expression<Func<Domain.Entities.TaxClass, bool>>>())).ReturnsAsync(true);
        var dupName = new CreateTaxClassCommand(ClassName: "ضريبة عامة", CalculationType: TaxCalculationTypes.Percentage, DefaultRate: 15m, Description: null);
        (await _validator.ValidateAsync(dupName)).IsValid.Should().BeFalse();
    }
}