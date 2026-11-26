using Domain.Constants;
using FluentValidation;

namespace Application.Features.Orders.OrderReturns.Commands.CreateOrderReturn
{
    public class CreateOrderReturnValidator : AbstractValidator<CreateOrderReturnCommand>
    {
        public CreateOrderReturnValidator()
        {
            // يتوقف عن الفحص فور إيجاد أول خطأ (لتحسين الأداء)
            CascadeMode = CascadeMode.StopOnFirstFailure;

            // فحص مفتاح عدم التكرار
            RuleFor(x => x.IdempotencyKey)
                .NotEmpty().WithMessage("مفتاح العملية (IdempotencyKey) مطلوب لمنع التكرار.");

            // فحص رقم الفاتورة الأصلية
            RuleFor(x => x.OriginalOrderId)
                .GreaterThan(0).WithMessage("رقم الفاتورة الأصلية غير صالح.");

            // فحص رقم الوردية
            RuleFor(x => x.PeriodId)
                .GreaterThan(0).WithMessage("رقم الوردية غير صالح.");

            // التأكد من وجود صنف واحد على الأقل في المرتجع
            RuleFor(x => x.Items)
                .NotEmpty().WithMessage("يجب تحديد صنف واحد على الأقل لإرجاعه.");

            // منع تكرار نفس سطر الفاتورة (OrderDetailId) أكثر من مرة في نفس طلب المرتجع
            RuleFor(x => x.Items)
                .Must(items => items.Select(i => i.OrderDetailId).Distinct().Count() == items.Count)
                .WithMessage("لا يمكن تكرار نفس سطر الفاتورة أكثر من مرة في نفس المرتجع. اجمع الكميات السليمة والتالفة في سطر واحد.");

            // فحص كل سطر عبر المفتش الفرعي
            RuleForEach(x => x.Items).SetValidator(new OrderReturnItemDtoValidator());
        }
    }

    public class OrderReturnItemDtoValidator : AbstractValidator<OrderReturnItemCommand>
    {
        public OrderReturnItemDtoValidator()
        {
            RuleFor(x => x.OrderDetailId)
            .GreaterThan(0).WithMessage("رقم سطر الفاتورة الأصلي غير صالح.");

            RuleFor(x => x.QuantityReturned)
                .GreaterThan(0).WithMessage("الكمية المرتجعة يجب أن تكون أكبر من الصفر.");

            // التأكد أن الكمية التالفة بين 0 وإجمالي الكمية المرتجعة
            RuleFor(x => x.DamagedQuantity)
                .GreaterThanOrEqualTo(0).WithMessage("الكمية التالفة لا يمكن أن تكون سالبة.")
                .LessThanOrEqualTo(x => x.QuantityReturned)
                .WithMessage("الكمية التالفة لا يمكن أن تتجاوز إجمالي الكمية المرتجعة للصنف.");

            RuleFor(x => x.ReasonTypeId)
                .GreaterThan(0).WithMessage("سبب الإرجاع غير صالح.");
        }
    }
}