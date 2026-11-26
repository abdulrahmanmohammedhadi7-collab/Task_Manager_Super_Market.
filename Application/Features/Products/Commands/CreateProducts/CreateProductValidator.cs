using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;


namespace Application.Features.Products.Commands.CreateProducts
{            

  
    public class CreateProductValidator : AbstractValidator<CreateProductCommand>
    {
        public CreateProductValidator(IProductRepository productRepo,IGenericRepository<ProductUnit> unitRepo)
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            // 1. فحص بيانات المنتج الأساسية
            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("اسم المنتج مطلوب.")
                .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length >= 3)
                .WithMessage("اسم المنتج يجب أن يحتوي على 3 أحرف حقيقية على الأقل.")
                .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length <= 200)
                .WithMessage("اسم المنتج يجب ألا يتجاوز 200 حرف.")
                .Must(n => n != null && !n.Contains("  "))
                .WithMessage("اسم المنتج لا يجب أن يحتوي على مسافات مزدوجة.")
                .MustAsync(async (name, ct) => !await productRepo.AnyAsync(p => p.Name == name.Trim() && p.IsActive))
                .WithMessage("اسم المنتج مسجل مسبقاً لمنتج فعال آخر.");

            RuleFor(x => x.CategoryId).GreaterThan(0).WithMessage("يجب اختيار قسم صالح.");

            RuleFor(x => x.SupplierId)
                .GreaterThan(0).WithMessage("رقم المورد غير صالح.")
                .When(x => x.SupplierId.HasValue);

            RuleFor(x => x.TaxClassId).GreaterThan(0).WithMessage("يجب اختيار فئة ضريبية صالحة.");

            RuleFor(x => x.MinStockLevel)
                .GreaterThanOrEqualTo(0m).WithMessage("الحد الأدنى للمخزون لا يمكن أن يكون سالباً.")
                .When(x => x.MinStockLevel.HasValue);

            // 2. فحص قائمة الوحدات (يجب وجود وحدة أساسية واحدة بالضبط معاملها 1!)
            RuleFor(x => x.Units)
                .NotEmpty().WithMessage("يجب إضافة وحدة واحدة على الأقل (الوحدة الأساسية بمعامل 1).")
                .Must(units => units.Count(u => u.PiecesPerUnit == 1m) == 1)
                .WithMessage("يجب أن يحتوي المنتج على وحدة أساسية واحدة فقط معامل تحويلها يساوي 1.")
                .Must(units => units.Select(u => u.UnitName.Trim().ToLowerInvariant()).Distinct().Count() == units.Count)
                .WithMessage("لا يمكن تكرار نفس اسم الوحدة لنفس المنتج.")
                .Must(units => units.Select(u => u.Barcode.Trim().ToLowerInvariant()).Distinct().Count() == units.Count)
                .WithMessage("لا يمكن تكرار نفس الباركود لأكثر من وحدة في نفس المنتج.");

            // 3. فحص كل وحدة على حدة
            RuleForEach(x => x.Units).ChildRules(unit =>
            {
                unit.RuleFor(u => u.UnitName)
                    .NotEmpty().WithMessage("اسم الوحدة مطلوب.")
                    .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length >= 2)
                    .WithMessage("اسم الوحدة يجب أن يحتوي على حرفين على الأقل.")
                    .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length <= 50)
                    .WithMessage("اسم الوحدة يجب ألا يتجاوز 50 حرفاً.")
                    .Must(n => n != null && !n.Contains("  "))
                    .WithMessage("اسم الوحدة لا يجب أن يحتوي على مسافات مزدوجة.");

                unit.RuleFor(u => u.Barcode)
                    .NotEmpty().WithMessage("الباركود مطلوب.")
                    .Must(b => !string.IsNullOrWhiteSpace(b) && b.Trim().Length >= 3 && b.Trim().Length <= 50 && !b.Trim().Contains(' '))
                    .WithMessage("الباركود يجب أن يكون بين 3 و 50 حرفاً بدون مسافات.");

                unit.RuleFor(u => u.PiecesPerUnit)
                    .GreaterThan(0m).WithMessage("معامل التحويل (PiecesPerUnit) يجب أن يكون أكبر من الصفر.");

                unit.RuleFor(u => u.CurrencyId)
                    .GreaterThan(0).WithMessage("عملة الوحدة غير صالحة.");

                unit.RuleFor(u => u.SalePrice)
                    .GreaterThanOrEqualTo(0m).WithMessage("سعر البيع لا يمكن أن يكون سالباً.");

                unit.RuleFor(u => u.InitialCostYER)
                    .GreaterThanOrEqualTo(0m).WithMessage("التكلفة المبدئية لا يمكن أن تكون سالبة.");
            });

            // 4. فحص عدم تكرار أي باركود من الباركودات المرسلة في قاعدة البيانات (استعلام واحد Bulk!)
            RuleFor(x => x.Units)
                .MustAsync(async (units, ct) =>
                {
                    var barcodes = units.Select(u => u.Barcode.Trim()).Distinct().ToList();
                    return !await unitRepo.AnyAsync(u => barcodes.Contains(u.Barcode) && u.IsActive);
                })
                .WithMessage("أحد الباركودات المدخلة مسجل مسبقاً لوحدة منتج فعال آخر.")
                .When(x => x.Units != null && x.Units.Count > 0);
        }
    } 
}
