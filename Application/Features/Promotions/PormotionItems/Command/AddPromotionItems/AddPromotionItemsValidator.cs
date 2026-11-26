

using FluentValidation;

namespace Application.Features.Promotions.PormotionItems.Command.AddPromotionItems
{
    public class AddPromotionItemsValidator : AbstractValidator<AddPromotionItemsCommand>
    {
        public AddPromotionItemsValidator()
        {
            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.PromoId)
                .GreaterThan(0)
                .WithMessage("رقم العرض الترويجي غير صالح.");

            RuleFor(x => x.TargetItemIds)
                .NotEmpty().WithMessage("يجب تحديد منتج أو قسم واحد على الأقل لإضافته للعرض.")
                .Must(ids => ids.Distinct().Count() == ids.Count)
                .WithMessage("لا يمكن تكرار نفس رقم المنتج أو القسم في الطلب نفسه.");

            RuleForEach(x => x.TargetItemIds)
                .GreaterThan(0)
                .WithMessage("أحد أرقام المنتجات أو الأقسام غير صالح.");
        }
    }
}

