using FluentValidation;


namespace Application.Features.Currencies.ExchangeRates.Commands.AddExchangeRate
{
    public class AddExchangeRateValidator : AbstractValidator<AddExchangeRateCommand>
    {
        public AddExchangeRateValidator()
        {
            RuleFor(x => x.CurrencyId)
                .GreaterThan(0).WithMessage("يجب تحديد عملة صحيحة.");

            RuleFor(x => x.RateToLocal)
                .GreaterThan(0).WithMessage("سعر الصرف يجب أن يكون رقماً موجباً أكبر من الصفر.");
        }
        /*CREATE TABLE ExchangeRates (
    RateID INT PRIMARY KEY IDENTITY(1,1),
    RateToLocal DECIMAL(18,4) NOT NULL, -- سعر الصرف مقابل العملة المحلية

    -- القيود: سعر الصرف يجب أن يكون أكبر من صفر
    CONSTRAINT CHK_PositiveRate CHECK (RateToLocal > 0),
    CONSTRAINT CK_ExchangeRates_Deactivation CHECK (
        IsActive = 1 OR (IsActive = 0 AND DeactivatedByUserID IS NOT NULL AND DeactivatedDate IS NOT NULL)
    )
);
GO

-- الفهارس (Indexes):

-- ضمان أنه لا يوجد سوى "سعر حالي واحد" (IsCurrent = 1) لكل عملة في نفس الوقت
CREATE UNIQUE INDEX UIX_OneCurrentRatePerCurrency ON ExchangeRates (CurrencyID) WHERE IsCurrent = 1;
GO
        USE Supermarket;
GO

-- إضافة شرط يمنع تعطيل العملة إذا كانت هي العملة الأساسية للنظام
ALTER TABLE Currencies 
ADD CONSTRAINT CK_IsBase_Active CHECK (IsBase = 0 OR IsActive = 1);
GO
        
         
         */
    }
}
