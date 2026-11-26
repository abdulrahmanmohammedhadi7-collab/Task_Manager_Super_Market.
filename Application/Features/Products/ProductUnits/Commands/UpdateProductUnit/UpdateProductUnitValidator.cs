using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;


namespace Application.Features.Products.ProductUnits.Commands.UpdateProductUnit
{
    public class UpdateProductUnitValidator : AbstractValidator<UpdateProductUnitCommand>
    {
        public UpdateProductUnitValidator(IGenericRepository<ProductUnit> repo)
        {

            CascadeMode = CascadeMode.StopOnFirstFailure;


            RuleFor(x => x.UnitId)
              .GreaterThan(0).WithMessage("معرف الوحدة غير صالح.");


            RuleFor(x => x.ProductId)
                .GreaterThan(0).WithMessage("يجب اختيار منتج صالح.");

            RuleFor(x => x.CurrencyId)
                .GreaterThan(0).WithMessage("يجب اختيار عملة صالحة.");

            RuleFor(x => x.PiecesPerUnit)
                .GreaterThan(0).WithMessage("عدد القطع يجب أن يكون أكبر من الصفر.");

            RuleFor(x => x.SalePrice)
                .GreaterThanOrEqualTo(0).WithMessage("السعر لا يمكن أن يكون سالباً.");

            RuleFor(x => x.UnitName)
               .NotEmpty().WithMessage("اسم الوحدة مطلوب.")
               .Must(x => x.Trim().Length >= 2).WithMessage("اسم الوحدة يجب أن يحتوي على حرفين على الأقل.")
               .MaximumLength(50).WithMessage("اسم الوحدة لا يجب أن يتجاوز 50 حرفاً.")
               .Must(x => !x.Contains("  ")).WithMessage("اسم الوحدة لا يجب أن يحتوي على مسافات متتالية.");


            RuleFor(x => x)
                .MustAsync(async (cmd, ct) =>
                    !await repo.AnyAsync(u => u.ProductId == cmd.ProductId && u.UnitName == cmd.UnitName.Trim() && u.IsActive == true && u.UnitId != cmd.UnitId))
                .WithName("UnitName")
                .WithMessage("اسم الوحدة هذا مسجل مسبقاً لهذا المنتج.");


            RuleFor(x => x.Barcode)
           .NotEmpty().WithMessage("الباركود مطلوب.")
           .Must(x => x.Trim().Length >= 3).WithMessage("الباركود يجب أن يكون 3 رموز على الأقل.")
           .Must(x => !x.Contains(" ")).WithMessage("الباركود لا يمكن أن يحتوي على أي مسافات.")
           .MaximumLength(50).WithMessage("الباركود لا يجب أن يتجاوز 50 حرفاً.");


            RuleFor(x => x)
                .MustAsync(async (cmd, ct) =>
                    !await repo.AnyAsync(u => u.Barcode == cmd.Barcode.Trim() && u.IsActive == true && u.UnitId != cmd.UnitId))
                .WithName("Barcode")
                .WithMessage("الباركود هذا مسجل مسبقاً لوحدة فعالة.");
        }
    }
}
