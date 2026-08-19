using Application.Interfaces.Repositories;
using FluentValidation;


namespace Application.Features.Products.Commands.CreateProducts
{
    public class CreateProductValidator : AbstractValidator<CreateProductCommand>
    {
        private readonly IProductRepository _repo;

        public CreateProductValidator(IProductRepository repo)
        {
            _repo = repo;

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.Name)
              .NotEmpty().WithMessage("اسم المنتج مطلوب.")
              .Must(name => name.Trim().Length >= 3).WithMessage("اسم المنتج يجب أن الا يقل عن 3 احرف.")
              .MaximumLength(200).WithMessage("اسم المنتج لا يجب ان يتعدا 200 حرفا")
              .Must(name => !name.Contains("  ")).WithMessage("اسم المنتج لا يجب أن يحتوي على مسافتين متتاليتين.");

            RuleFor(x => x.CategoryId).GreaterThan(0).WithMessage("رقم القسم غير صالح.");
            RuleFor(x => x.TaxClassId).GreaterThan(0).WithMessage("رقم فئة الضريبة غير صالح.");
            RuleFor(x => x.MinStockLevel).GreaterThanOrEqualTo(0).WithMessage("الحد الأدنى للمخزون لا يمكن أن يكون سالباً.");

            RuleFor(x => x.SupplierId)
           .GreaterThan(0).When(x => x.SupplierId.HasValue)
           .WithMessage("إذا تم تحديد مورد، يجب إرسال رقم مورد صحيح أكبر من صفر. إذا لم يوجد مورد، أرسل القيمة Null."); 
           
            RuleFor(x => x.Name)
                 .MustAsync(async (name, ct) =>
                   !await _repo.AnyAsync(p => p.Name == name.Trim() && p.IsActive == true))
               .WithMessage(cmd => $"يوجد منتج نشط بنفس الاسم '{cmd.Name}' مسبقاً في النظام.");
        }

        /*- ==========================================
CREATE TABLE Products (
    ProductID INT PRIMARY KEY IDENTITY(1,1), 
    Name NVARCHAR(200) NOT NULL, 
    
    -- مفاتيح الربط (Foreign Keys) مع الجداول الأخرى
    CategoryID INT FOREIGN KEY REFERENCES Categories(CategoryID), 
    SupplierID INT FOREIGN KEY REFERENCES Suppliers(SupplierID), 
    BaseCurrencyID INT NOT NULL DEFAULT 1 FOREIGN KEY REFERENCES Currencies(CurrencyID),
    TaxClassID INT NOT NULL DEFAULT 1 FOREIGN KEY REFERENCES TaxClasses(TaxClassID),
    
    -- خصائص المنتج
    MinStockLevel DECIMAL(18,3) NOT NULL DEFAULT 5, 
    ImagePath NVARCHAR(MAX) NULL, 
    IsReturnable BIT DEFAULT 1, 
    IsQuickItem BIT NOT NULL DEFAULT 0, 
    IsActive BIT DEFAULT 1, 
    

    -- القيود والشروط (Constraints):
    
    -- 1. التأكد من أن اسم المنتج يتكون من 3 حروف على الأقل بعد إزالة الفراغات
    CONSTRAINT CK_ProductName_Length CHECK (LEN(LTRIM(RTRIM(Name))) >= 3),
    
    -- 2. شرط التعطيل الآمن (Soft Delete Validation)
    CONSTRAINT CK_Products_Deactivation CHECK (
        IsActive = 1 OR (IsActive = 0 AND DeactivatedByUserID IS NOT NULL AND DeactivatedDate IS NOT NULL)
    )
);
GO

-- ==========================================
-- الفهارس لمنع التكرار وتسريع البحث (Indexes)
-- ==========================================

-- 1.منع تكرار اسم المنتج اذا كان نشط
      CREATE UNIQUE INDEX UQ_ProductName_Active ON Products(Name) WHERE IsActive = 1;
GO*/
    }
}
