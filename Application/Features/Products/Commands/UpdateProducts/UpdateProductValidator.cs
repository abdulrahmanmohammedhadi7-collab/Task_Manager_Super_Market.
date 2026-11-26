using Application.Interfaces.Persistence;
using FluentValidation;


namespace Application.Features.Products.Commands.UpdateProducts
{

        public class UpdateProductValidator : AbstractValidator<UpdateProductCommand>
        {
            public UpdateProductValidator(IProductRepository productRepo)
            {
                CascadeMode = CascadeMode.StopOnFirstFailure;

                RuleFor(x => x.ProductId).GreaterThan(0).WithMessage("رقم المنتج غير صالح.");

                RuleFor(x => x.Name)
                    .NotEmpty().WithMessage("اسم المنتج مطلوب.")
                    .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length >= 3)
                    .WithMessage("اسم المنتج يجب أن يحتوي على 3 أحرف حقيقية على الأقل.")
                    .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length <= 200)
                    .WithMessage("اسم المنتج يجب ألا يتجاوز 200 حرف.")
                    .Must(n => n != null && !n.Contains("  "))
                    .WithMessage("اسم المنتج لا يجب أن يحتوي على مسافات مزدوجة.");

                RuleFor(x => x)
                    .MustAsync(async (cmd, ct) => !await productRepo.AnyAsync(
                        p => p.ProductId != cmd.ProductId && p.Name == cmd.Name.Trim() && p.IsActive))
                    .WithMessage("اسم المنتج مسجل لمنتج فعال آخر مسبقاً.")
                    .When(x => x.ProductId > 0 && !string.IsNullOrWhiteSpace(x.Name));

                RuleFor(x => x.CategoryId).GreaterThan(0).WithMessage("يجب اختيار قسم صالح.");
                RuleFor(x => x.SupplierId).GreaterThan(0).When(x => x.SupplierId.HasValue).WithMessage("رقم المورد غير صالح.");
                RuleFor(x => x.TaxClassId).GreaterThan(0).WithMessage("يجب اختيار فئة ضريبية صالحة.");
                RuleFor(x => x.MinStockLevel).GreaterThanOrEqualTo(0m).WithMessage("الحد الأدنى للمخزون لا يمكن أن يكون سالباً.");
            }
        }
}

