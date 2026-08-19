using Application.Interfaces.Repositories;
using FluentValidation;


namespace Application.Features.Products.Commands.UpdateProducts
{
    public class UpdateProductValidator : AbstractValidator<UpdateProductCommand>
    {
        private readonly IProductRepository _repo;

        public UpdateProductValidator(IProductRepository repo)
        {
            _repo = repo;

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.ProductId)
            .GreaterThan(0)
            .WithMessage("رقم المنتج غير صالح.");


            RuleFor(x => x.Name)
              .NotEmpty().WithMessage("اسم المنتج مطلوب.")
              .Must(name => name.Trim().Length >= 3).WithMessage("اسم المنتج يجب أن الا يقل عن 3 احرف.")
              .MaximumLength(200).WithMessage("اسم المنتج لا يجب ان يتعدا 200 حرفا")
              .Must(name => !name.Contains("  ")).WithMessage("اسم المنتج لا يجب أن يحتوي على مسافتين متتاليتين.");


            RuleFor(x => x.CategoryId)
                .GreaterThan(0).WithMessage("يجب اختيار قسم صالح للمنتج.");

            RuleFor(x => x.TaxClassId)
                .GreaterThan(0).WithMessage("يجب اختيار نوع ضريبي صحيح.");

            RuleFor(x => x.MinStockLevel)
                .GreaterThanOrEqualTo(0).WithMessage("الحد الأدنى للمخزون لا يمكن أن يكون أقل من صفر.");

            RuleFor(x => x.SupplierId)
         .GreaterThan(0).When(x => x.SupplierId.HasValue)
         .WithMessage("إذا تم تحديد مورد، يجب إرسال رقم مورد صحيح أكبر من صفر. إذا لم يوجد مورد، أرسل القيمة Null.");



            RuleFor(x => x)
                .MustAsync(async (cmd, ct) =>
                    !await _repo.AnyAsync(p =>
                        p.Name == cmd.Name.Trim() &&
                        p.IsActive == true &&
                        p.ProductId != cmd.ProductId)) 
                .WithName("Name")
                .WithMessage(cmd => $"اسم المنتج '{cmd.Name}' مُستخدم لمنتج آخر نشط.");
        }
    }
}
