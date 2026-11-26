using Application.Features.Orders.Commands.CreateOrder;
using Domain.Entities;
using FluentValidation;


namespace Application.Features.Orders.Commands.CreateOrder;

public class CreateOrderValidator : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderValidator()
    {
        // يتوقف عن الفحص فور إيجاد أول خطأ (لتحسين الأداء)
        CascadeMode = CascadeMode.StopOnFirstFailure;

        // فحص مفتاح منع التكرار
        RuleFor(x => x.IdempotencyKey)
            .NotEmpty().WithMessage("مفتاح العملية (IdempotencyKey) مطلوب لمنع التكرار.");

        // فحص الورديات وأنواع الطلبات
        RuleFor(x => x.PeriodId)
            .GreaterThan(0).WithMessage("رقم الوردية غير صالح.");

        // فحص العميل (إذا تم إرساله، يجب أن يكون أكبر من صفر)
        RuleFor(x => x.CustomerId)
            .GreaterThan(0).When(x => x.CustomerId.HasValue).WithMessage("رقم العميل غير صالح.");

        RuleFor(x => x.Notes)
               .MaximumLength(1000).WithMessage("الملاحظات يجب ألا تتجاوز 1000 حرف.")
               .When(x => !string.IsNullOrEmpty(x.Notes));

        RuleFor(x => x.Payments!)
            .Must(payments =>
            {
                var withRef = payments
                    .Where(p => !string.IsNullOrWhiteSpace(p.ReferenceNumber))
                    .Select(p => (p.MethodId, p.AccountId, Ref: p.ReferenceNumber!.Trim()))
                    .ToList();
                return withRef.Distinct().Count() == withRef.Count;
            })
            .WithMessage("لا يمكن تكرار نفس رقم المرجع لنفس الحساب وطريقة الدفع في نفس الفاتورة.")
            .When(x => x.Payments != null && x.Payments.Count > 0);


        // فحص سلة المشتريات (يجب ألا تكون فارغة)
        RuleFor(x => x.Details)
            .NotEmpty().WithMessage("سلة المشتريات فارغة. يجب إضافة صنف واحد على الأقل.");

        // توجيه الفحص الداخلي لتفاصيل السلة
        RuleForEach(x => x.Details).SetValidator(new CreateOrderDetailValidator());

        // توجيه الفحص الداخلي لعمليات الدفع (إن وجدت)
        RuleForEach(x => x.Payments).SetValidator(new CreateOrderPaymentValidator())
            .When(x => x.Payments != null && x.Payments.Count > 0);
    }


}


// ==============================================================================
// 2. مفتش تفاصيل السلة (Order Details Validator)
// ==============================================================================
public class CreateOrderDetailValidator : AbstractValidator<CreateOrderDetailCommand>
{
    public CreateOrderDetailValidator()
    {
        RuleFor(x => x.UnitId)
            .GreaterThan(0).WithMessage("رقم وحدة المنتج غير صالح.");

        // الكمية يجب أن تكون أكبر من الصفر (يطابق قيد CK_Quantity_Positive في الداتا بيز)
        RuleFor(x => x.Quantity)
            .GreaterThan(0).WithMessage("الكمية المباعة يجب أن تكون أكبر من الصفر.");

        // 🚨 ملاحظة معمارية: 
        // فحص (الخصم لا يتجاوز قيمة الصنف) تم نقله إلى الهاندلر، لأننا لا نستقبل UnitPrice 
        // من الفرونت إند لحماية النظام من التلاعب بالأسعار.
    }
}


// ==============================================================================
// 3. مفتش عمليات الدفع (Order Payments Validator) - [جـديـد]
// ==============================================================================
public class CreateOrderPaymentValidator : AbstractValidator<CreateOrderPaymentCommand>
{
    public CreateOrderPaymentValidator()
    {
        RuleFor(x => x.MethodId)
            .GreaterThan(0).WithMessage("طريقة الدفع غير صالحة.");

        RuleFor(x => x.AccountId)
            .GreaterThan(0).WithMessage("الحساب المالي (الخزينة/البنك) غير صالح.");

        RuleFor(x => x.CurrencyId)
            .GreaterThan(0).WithMessage("عملة الدفع غير صالحة.");

        // المبلغ المدفوع يجب أن يكون أكبر من الصفر (يطابق قيد CHK_PositiveAmount)
        RuleFor(x => x.Amount)
            .GreaterThan(0).WithMessage("المبلغ المدفوع يجب أن يكون أكبر من الصفر.");

        RuleFor(x => x.ReferenceNumber)
              .MaximumLength(100).WithMessage("رقم المرجع يجب ألا يتجاوز 100 حرف.")
              .When(x => !string.IsNullOrEmpty(x.ReferenceNumber));

    }
}

