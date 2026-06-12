using Application.Interfaces.Repositories;
using FluentValidation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Products.Commands.UpdateProducts
{
    public class UpdateProductValidator : AbstractValidator<UpdateProductCommand>
    {
        private readonly IProductRepository _repo;

        public UpdateProductValidator(IProductRepository repo)
        {
            _repo = repo;

            RuleFor(x => x.ProductId)
            .GreaterThan(0)
            .WithMessage("رقم المنتج غير صالح.");

            RuleFor(x => x.Name)
                .NotEmpty()
                .WithMessage("اسم المنتج مطلوب.")
                .MinimumLength(3)
                .WithMessage("اسم المنتج يجب ألا يقل عن 3 أحرف.")
                .MaximumLength(200)
                .WithMessage("اسم المنتج يجب ألا يتجاوز 200 حرف.");

            RuleFor(x => x.CategoryId)
                .GreaterThan(0)
                .WithMessage("يجب اختيار قسم صالح للمنتج.");

            RuleFor(x => x.TaxClassId)
                .GreaterThan(0)
                .WithMessage("يجب اختيار نوع ضريبي صحيح.");

            RuleFor(x => x.MinStockLevel)
                .GreaterThanOrEqualTo(0)
                .WithMessage("الحد الأدنى للمخزون لا يمكن أن يكون أقل من صفر.");


            RuleFor(x => x)
                .MustAsync(async (cmd, ct) => await _repo.IsProductNameUniqueAsync(cmd.Name, cmd.SupplierId, cmd.ProductId))
                .WithName("Name")
                .WithMessage("يوجد منتج بنفس الاسم لهذا المورد مسبقاً.");
        }
    }
}
