
using FluentValidation;
using Application.Interfaces.Persistence;

namespace Application.Features.Categories.Commands.CreateCategory;

public class CreateCategoryValidator : AbstractValidator<CreateCategoryCommand>
{
    private readonly ICategoryRepository _categoryRepository;

    public CreateCategoryValidator(ICategoryRepository categoryRepository)
    {
        _categoryRepository = categoryRepository;


        CascadeMode = CascadeMode.StopOnFirstFailure;

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("اسم القسم مطلوب.")
            .Must(name => name.Trim().Length >= 3).WithMessage("اسم القسم يجب أن يكون 3 أحرف على الأقل.")
            .MaximumLength(100).WithMessage("الاسم يجب الا يتعدى 100 حرفا")
            .Must(name => !name.Contains("  "))
            .WithMessage("اسم القسم لا يجب أن يحتوي على مسافات مزدوجة متتالية.");


        RuleFor(x => x.ParentCategoryId)
            .GreaterThan(0).WithMessage("رقم القسم الأب يجب أن يكون رقماً صحيحاً أكبر من الصفر.")
            .When(x => x.ParentCategoryId.HasValue);


        RuleFor(x => x)
            .MustAsync(async (command, ct) =>
            {
                return !await _categoryRepository.AnyAsync(c =>
                    c.Name == command.Name.Trim() &&
                    c.ParentCategoryId == command.ParentCategoryId);
            })
            .WithMessage(x => $"اسم القسم '{x.Name}' موجود مسبقاً في هذا المستوى.");

    }
    
}
/*-- ==========================================
CREATE TABLE Categories (
    CategoryID INT PRIMARY KEY IDENTITY(1,1),
    Name NVARCHAR(100) NOT NULL,
    ParentCategoryID INT NULL, -- إذا كان NULL يعني أنه قسم رئيسي

    -- القيود والشروط (Constraints):
    
    -- 1. ربط القسم بالأب (شجرة الأقسام)
    CONSTRAINT FK_Category_Parent FOREIGN KEY (ParentCategoryID) REFERENCES Categories(CategoryID),
    
    -- 2. منع القسم من أن يكون أباً لنفسه
    CONSTRAINT CHK_Category_NotOwnParent CHECK (ParentCategoryID <> CategoryID),
    
    -- 3. تنظيف اسم القسم (يجب أن يكون 3 حروف على الأقل، وبدون مسافات خاطئة)
    CONSTRAINT CK_CategoryName_Clean CHECK (LEN(LTRIM(RTRIM(Name))) >= 3 AND Name NOT LIKE ' %' AND Name NOT LIKE '%  %'),
    
    -- 4. شرط التعطيل الآمن (يجب تسجيل من قام بالتعطيل ومتى)
    CONSTRAINT CK_Categories_Deactivation CHECK (
        IsActive = 1 OR (IsActive = 0 AND DeactivatedByUserID IS NOT NULL AND DeactivatedDate IS NOT NULL)
    )
);
GO

-- ==========================================
-- الفهارس لمنع التكرار (Unique Indexes)
-- ==========================================

-- منع تكرار اسم القسم إذا كان قسماً رئيسياً
CREATE UNIQUE INDEX UQ_CategoryName_Root ON Categories(Name) WHERE ParentCategoryID IS NULL;
GO

-- منع تكرار اسم القسم الفرعي داخل نفس القسم الرئيسي
CREATE UNIQUE INDEX UQ_CategoryName_Child ON Categories(Name, ParentCategoryID) WHERE ParentCategoryID IS NOT NULL;
GO

-- ==========================================
-- تريجر التعطيل المتسلسل (Cascading Soft Delete)
-- ==========================================*/
