using Application.Interfaces.Persistence;
using Domain.Constants;
using Domain.Entities;
using FluentValidation;

namespace Application.Features.Suppliers.Commands.CreateSupplierPayment
{
    public class CreateSupplierPaymentValidator : AbstractValidator<CreateSupplierPaymentCommand>
    {
        private readonly IGenericRepository<CashTransaction> _cashRepo;

        public CreateSupplierPaymentValidator(IGenericRepository<CashTransaction> cashRepo)
        {
            _cashRepo = cashRepo;

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.IdempotencyKey)
                .NotEmpty().WithMessage("مفتاح منع التكرار (IdempotencyKey) مطلوب.");

            RuleFor(x => x.SupplierId)
                .GreaterThan(0).WithMessage("رقم المورد غير صالح.");

            RuleFor(x => x.CurrencyId)
                .GreaterThan(0).WithMessage("يجب تحديد عملة السداد.");

            // ✅ منع تمرير PeriodId = 0 أو سالب عند إرساله
            RuleFor(x => x.PeriodId)
                .GreaterThan(0).WithMessage("رقم الوردية غير صالح.")
                .When(x => x.PeriodId.HasValue);

            RuleFor(x => x.ExchangeRate)
                .GreaterThan(0m).WithMessage("سعر الصرف يجب أن يكون أكبر من الصفر.")
                .When(x => x.ExchangeRate.HasValue);

            RuleFor(x => x)
                .Must(x => !x.ExchangeRate.HasValue || x.ExchangeRate.Value == 1m)
                .WithMessage("سعر الصرف للعملة الأساسية (اليمني) يجب أن يكون 1.")
                .When(x => x.CurrencyId == CurrencyConsts.YER);

            RuleFor(x => x.Notes)
                .MaximumLength(1000).WithMessage("الملاحظات يجب ألا تتجاوز 1000 حرف.")
                .When(x => !string.IsNullOrEmpty(x.Notes));

            RuleFor(x => x.SpecificInvoiceIdsToPay)
                .Must(ids => ids!.All(id => id > 0) && ids!.Distinct().Count() == ids!.Count)
                .WithMessage("قائمة الفواتير المحددة للسداد تحتوي على أرقام غير صالحة أو مكررة.")
                .When(x => x.SpecificInvoiceIdsToPay != null && x.SpecificInvoiceIdsToPay.Count > 0);

            RuleFor(x => x.Payments)
                .NotEmpty().WithMessage("يجب إدخال دفعة مالية واحدة على الأقل.")
                .Must(payments =>
                {
                    var withRef = payments
                        .Where(p => !string.IsNullOrWhiteSpace(p.ReferenceNumber))
                        // ✅ مطابقة غير حساسة لحالة الأحرف (tr-1 == TR-1)
                        .Select(p => (p.MethodId, p.AccountId, Ref: p.ReferenceNumber!.Trim().ToUpperInvariant()))
                        .ToList();
                    return withRef.Distinct().Count() == withRef.Count;
                })
                .WithMessage("لا يمكن تكرار نفس رقم المرجع لنفس الحساب وطريقة الدفع في نفس السند.");

            RuleForEach(x => x.Payments).ChildRules(pay =>
            {
                pay.RuleFor(p => p.MethodId).GreaterThan(0).WithMessage("طريقة الدفع غير صالحة.");
                pay.RuleFor(p => p.AccountId).GreaterThan(0).WithMessage("الحساب المالي غير صالح.");
                pay.RuleFor(p => p.Amount).GreaterThan(0m).WithMessage("مبلغ الدفعة يجب أن يكون أكبر من الصفر.");
                pay.RuleFor(p => p.ReferenceNumber)
                    .MaximumLength(100).WithMessage("رقم المرجع يجب ألا يتجاوز 100 حرف.")
                    .When(p => !string.IsNullOrEmpty(p.ReferenceNumber));

                pay.RuleFor(p => p)
                    .MustAsync(async (dto, ct) => !await _cashRepo.AnyAsync(
                        c => c.MethodId == dto.MethodId
                          && c.AccountId == dto.AccountId
                          && c.ReferenceNumber == dto.ReferenceNumber!.Trim()
                          && c.IsActive))
                    .WithMessage("رقم المرجع المالي هذا مستخدم مسبقاً على نفس الحساب وطريقة الدفع.")
                    .When(p => p.MethodId > 0 && p.AccountId > 0 && !string.IsNullOrWhiteSpace(p.ReferenceNumber));
            });
        }
    }
}