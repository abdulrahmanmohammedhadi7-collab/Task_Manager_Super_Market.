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

            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("اسم المنتج مطلوب.")
                .MinimumLength(3).WithMessage("اسم المنتج يجب أن يكون 3 أحرف على الأقل.")
                .MaximumLength(200).WithMessage("اسم المنتج لا يمكن أن يتجاوز 200 حرف.");

            RuleFor(x => x.CategoryId).GreaterThan(0).WithMessage("رقم القسم غير صالح.");
            RuleFor(x => x.TaxClassId).GreaterThan(0).WithMessage("رقم فئة الضريبة غير صالح.");
            RuleFor(x => x.MinStockLevel).GreaterThanOrEqualTo(0).WithMessage("الحد الأدنى للمخزون لا يمكن أن يكون سالباً.");

            // 🌟 القيد المعقد: لا يتكرر الاسم لنفس المورد
            RuleFor(x => x)
                .MustAsync(async (cmd, ct) => await _repo.IsProductNameUniqueAsync(cmd.Name, cmd.SupplierId))
                .WithName("Name")
                .WithMessage("يوجد منتج بنفس الاسم لهذا المورد مسبقاً.");
        }
    }
}
