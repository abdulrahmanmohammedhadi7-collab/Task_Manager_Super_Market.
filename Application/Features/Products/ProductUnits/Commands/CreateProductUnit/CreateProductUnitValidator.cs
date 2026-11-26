using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;


namespace Application.Features.Products.ProductUnits.Commands.CreateProductUnit
{

    public class CreateProductUnitValidator : AbstractValidator<CreateProductUnitCommand>
    {
        public CreateProductUnitValidator(IGenericRepository<ProductUnit> unitRepo)
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.ProductId).GreaterThan(0).WithMessage("رقم المنتج غير صالح.");
            RuleFor(x => x.CurrencyId).GreaterThan(0).WithMessage("العملة غير صالحة.");
            RuleFor(x => x.PiecesPerUnit).GreaterThan(0m).WithMessage("معامل التحويل يجب أن يكون أكبر من الصفر.");
            RuleFor(x => x.SalePrice).GreaterThanOrEqualTo(0m).WithMessage("سعر البيع لا يمكن أن يكون سالباً.");
            RuleFor(x => x.InitialCostYER).GreaterThanOrEqualTo(0m).WithMessage("التكلفة المبدئية لا يمكن أن تكون سالبة.");

            RuleFor(x => x.UnitName)
                .NotEmpty().WithMessage("اسم الوحدة مطلوب.")
                .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length >= 2 && n.Trim().Length <= 50 && !n.Contains("  "))
                .WithMessage("اسم الوحدة يجب أن يكون بين حرفين و 50 حرفاً بدون مسافات مزدوجة.");

            RuleFor(x => x.Barcode)
                .NotEmpty().WithMessage("الباركود مطلوب.")
                .Must(b => !string.IsNullOrWhiteSpace(b) && b.Trim().Length >= 3 && b.Trim().Length <= 50 && !b.Trim().Contains(' '))
                .WithMessage("الباركود يجب أن يكون بين 3 و 50 حرفاً بدون مسافات.")
                .MustAsync(async (barcode, ct) => !await unitRepo.AnyAsync(u => u.Barcode == barcode.Trim() && u.IsActive))
                .WithMessage("هذا الباركود مستخدم مسبقاً لوحدة فعالة أخرى.");

            RuleFor(x => x)
                .MustAsync(async (cmd, ct) => !await unitRepo.AnyAsync(
                    u => u.ProductId == cmd.ProductId && u.UnitName == cmd.UnitName.Trim() && u.IsActive))
                .WithMessage("اسم هذه الوحدة مسجل مسبقاً لنفس المنتج.")
                .When(x => x.ProductId > 0 && !string.IsNullOrWhiteSpace(x.UnitName));
        }
    }
}
