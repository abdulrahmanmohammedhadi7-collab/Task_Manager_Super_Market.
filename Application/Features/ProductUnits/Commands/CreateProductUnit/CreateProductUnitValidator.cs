using Application.Interfaces;
using FluentValidation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.ProductUnits.Commands.CreateProductUnit
{
    public class CreateProductUnitValidator : AbstractValidator<CreateProductUnitCommand>
    {
        public CreateProductUnitValidator(IProductUnitRepository repo)
        {
            RuleFor(x => x.ProductId)
                .GreaterThan(0)
                .WithMessage("يجب اختيار منتج صالح.");

            RuleFor(x => x.CurrencyId)
                .GreaterThan(0)
                .WithMessage("يجب اختيار عملة صالحة.");

            RuleFor(x => x.PiecesPerUnit)
                .GreaterThan(0)
                .WithMessage("عدد القطع في الوحدة يجب أن يكون أكبر من الصفر.");

            RuleFor(x => x.SalePrice)
                .GreaterThanOrEqualTo(0)
                .WithMessage("السعر لا يمكن أن يكون سالباً.");

            RuleFor(x => x.UnitName)
                .NotEmpty()
                .WithMessage("اسم الوحدة مطلوب.")
                .MaximumLength(50)
                .WithMessage("اسم الوحدة لا يجب أن يتجاوز 50 حرفاً.");

            RuleFor(x => x)
              .MustAsync(async (cmd, ct) => await repo.IsUnitNameUniqueForProductAsync(cmd.ProductId, cmd.UnitName))
              .WithName("UnitName")
              .WithMessage("اسم الوحدة هذا مسجل مسبقاً لهذا المنتج.");

            RuleFor(x => x.Barcode)
                .NotEmpty()
                .WithMessage("الباركود مطلوب.")
                .MaximumLength(50)
                .WithMessage("الباركود لا يجب أن يتجاوز 50 حرفاً.")
                .MustAsync(async (bc, ct) => await repo.IsBarcodeUniqueAsync(bc))
                .WithMessage("الباركود هذا مسجل مسبقاً لوحدة فعالة.");
        }
    }
}
