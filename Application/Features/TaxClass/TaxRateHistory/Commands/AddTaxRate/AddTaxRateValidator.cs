

using Application.Interfaces;
using FluentValidation;

namespace Application.Features.TaxClass.TaxRateHistory.Commands.AddTaxRate
{
    public class AddTaxRateValidator : AbstractValidator<AddTaxRateCommand>
    {
        public AddTaxRateValidator(IGenericRepository<Domain.Entities.TaxClass> taxClassRepo)
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.RatePercentage)
                .GreaterThanOrEqualTo(0)
                .WithMessage("قيمة الضريبة لا يمكن أن تكون سالبة.");

            RuleFor(x => x.TaxClassId)
                .GreaterThan(0).WithMessage("معرف فئة الضريبة غير صالح.");
              
        }
    }
}

/*-- مفتاح الربط بالفئة الأساسية
TaxClassID INT NOT NULL FOREIGN KEY REFERENCES TaxClasses(TaxClassID),

-- النسبة المئوية للضريبة (مثال: 15.00)
RatePercentage DECIMAL(5,2) NOT NULL,

EffectiveDate DATETIME2(3) NOT NULL DEFAULT SYSDATETIME(),
IsActive BIT DEFAULT 1,


-- القيود: نسبة الضريبة يجب أن تكون منطقية (بين 0 و 100%)
CONSTRAINT CK_RatePercentage_Range CHECK (RatePercentage >= 0 AND RatePercentage <= 100),
CONSTRAINT CK_TaxRateHistory_Deactivation CHECK (
    IsActive = 1 OR (IsActive = 0 AND DeactivatedByUserID IS NOT NULL AND DeactivatedDate IS NOT NULL)
)*/
