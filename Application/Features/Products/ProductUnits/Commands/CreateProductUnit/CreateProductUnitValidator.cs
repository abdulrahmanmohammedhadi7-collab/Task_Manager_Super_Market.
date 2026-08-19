using Application.Interfaces;
using Domain.Entities;
using FluentValidation;


namespace Application.Features.Products.ProductUnits.Commands.CreateProductUnit
{
    public class CreateProductUnitValidator : AbstractValidator<CreateProductUnitCommand>
    {
        public CreateProductUnitValidator(IGenericRepository<ProductUnit> repo)
        {

            CascadeMode = CascadeMode.StopOnFirstFailure;


            RuleFor(x => x.ProductId)
                .GreaterThan(0).WithMessage("يجب اختيار منتج صالح.");

            RuleFor(x => x.CurrencyId)
                .GreaterThan(0).WithMessage("يجب اختيار عملة صالحة.");

            RuleFor(x => x.PiecesPerUnit)
                .GreaterThan(0).WithMessage("عدد القطع في الوحدة يجب أن يكون أكبر من الصفر.");

            RuleFor(x => x.SalePrice)
                .GreaterThanOrEqualTo(0).WithMessage("السعر لا يمكن أن يكون سالباً.");

            RuleFor(x => x.UnitName)
                .NotEmpty().WithMessage("اسم الوحدة مطلوب.")
                .Must(x => x.Trim().Length >=2 ).WithMessage("اسم الوحدة يجب أن يحتوي على حرفين على الأقل.")
                .MaximumLength(50).WithMessage("اسم الوحدة لا يجب أن يتجاوز 50 حرفاً.")
                .Must(x => !x.Contains("  ")).WithMessage("اسم الوحدة لا يجب أن يحتوي على مسافات متتالية.");

            RuleFor(x => x)
                .MustAsync(async (cmd, ct) =>
                !await repo.AnyAsync(u => u.ProductId == cmd.ProductId && u.UnitName == cmd.UnitName.Trim() && u.IsActive == true))
                .WithName("UnitName")
                .WithMessage("اسم الوحدة هذا مسجل مسبقاً لهذا المنتج.");

            RuleFor(x => x.Barcode)
                .NotEmpty().WithMessage("الباركود مطلوب.")
                .Must(bc => bc.Trim().Length >= 3).WithMessage("الباركود يجب أن يكون 3 رموز على الأقل.")
                .Must(bc => !bc.Contains(" ")).WithMessage("الباركود لا يمكن أن يحتوي على أي مسافات.")
                .MaximumLength(50).WithMessage("الباركود لا يجب أن يتجاوز 50 حرفاً.")
                .MustAsync(async (bc, ct) =>
                !await repo.AnyAsync(u => u.Barcode == bc.Trim() && u.IsActive == true))
               .WithMessage("الباركود هذا مسجل مسبقاً لوحدة فعالة.");
        }

        /*-- ==========================================
-- جدول وحدات المنتجات (ProductUnits)
-- ==========================================
CREATE TABLE ProductUnits (
    UnitID INT PRIMARY KEY IDENTITY(1,1), 
    
    ProductID INT NOT NULL,
    CurrencyID INT NOT NULL, 
    
    UnitName NVARCHAR(50) NOT NULL, 
    Barcode NVARCHAR(50) NOT NULL,  
    PiecesPerUnit DECIMAL(18,3) NOT NULL, 
    SalePrice DECIMAL(18,4) NOT NULL DEFAULT 0,

    1-لا يمكن إضافة وحدة لمنتج غير موجود
    CONSTRAINT FK_Product_Units FOREIGN KEY (ProductID) REFERENCES Products(ProductID),
    2-لا يسمح بإضافة وحدة مرتبطة بعملة غير موجودة
    CONSTRAINT FK_Currency_Units FOREIGN KEY (CurrencyID) REFERENCES Currencies(CurrencyID),
    3-لا يسمح بأن تكونPiecesPerUnt صفر أو سالب.
    CONSTRAINT CK_Pieces_Positive CHECK (PiecesPerUnit > 0),
    4- لا يمكن ان يحتوي الباركود على مسافات وايضا اقل باركود يكون من 3 خانات
     CONSTRAINT CK_Barcode_Clean CHECK  ((len(ltrim(rtrim([Barcode])))>=(3) AND NOT [Barcode] like '% %'))
    5- لا يمكن ان يحتوي اسم الوحدة على مسافتين واقل اسم يكون من حرفين
     CONSTRAINT [CK_UnitName_Clean] CHECK  ((len(ltrim(rtrim([UnitName])))>=(2) AND NOT [UnitName] like ' %' AND NOT [UnitName] like '%  %'))

    CONSTRAINT CK_ProductUnits_Deactivation CHECK (
        IsActive = 1 OR (IsActive = 0 AND DeactivatedByUserID IS NOT NULL AND DeactivatedDate IS NOT NULL)
    )
);
GO

-- ==========================================
-- الفهارس لمنع التكرار (Unique Indexes)
-- ==========================================

-- 1. منع تكرار الباركود في النظام للوحدات الفعالة
CREATE UNIQUE INDEX UQ_ProductUnits_Barcode 
ON ProductUnits(Barcode) 
WHERE IsActive = 1;
GO

-- 2. منع تكرار نفس "اسم الوحدة" لنفس "المنتج" للوحدات الفعالة (إضافتك الممتازة)
CREATE UNIQUE INDEX UQ_Product_UnitName 
ON ProductUnits(ProductID, UnitName) 
WHERE IsActive = 1;
GO*/
    }
}
