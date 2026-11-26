using Application.Interfaces.Persistence;
using Domain.Entities;
using FluentValidation;


namespace Application.Features.PurchaseInvoices.PurchaseReturns.Commands.CreatePurchaseReturn
{
    public class CreatePurchaseReturnValidator : AbstractValidator<CreatePurchaseReturnCommand>
    {

            private readonly IGenericRepository<CashTransaction> _cashRepo;

            public CreatePurchaseReturnValidator(IGenericRepository<CashTransaction> cashRepo)
            {
                _cashRepo = cashRepo;

                   CascadeMode = CascadeMode.StopOnFirstFailure;

                RuleFor(x => x.IdempotencyKey)
                    .NotEmpty().WithMessage("مفتاح منع التكرار (IdempotencyKey) مطلوب.");

                RuleFor(x => x.PurchaseInvoiceId)
                    .GreaterThan(0).WithMessage("رقم فاتورة المشتريات الأصلية غير صالح.");

                RuleFor(x => x.LocationId)
                    .GreaterThan(0).WithMessage("رقم المخزن غير صالح.")
                    .When(x => x.LocationId.HasValue);

                RuleFor(x => x.CashRefundAccountId)
                    .GreaterThan(0).WithMessage("رقم الحساب المالي غير صالح.")
                    .When(x => x.CashRefundAccountId.HasValue);

                RuleFor(x => x.CashRefundMethodId)
                    .GreaterThan(0).WithMessage("رقم طريقة الاستلام غير صالح.")
                    .When(x => x.CashRefundMethodId.HasValue);

                RuleFor(x => x.CashRefundReferenceNumber)
                    .MaximumLength(100).WithMessage("رقم المرجع يجب ألا يتجاوز 100 حرف.")
                    .When(x => !string.IsNullOrEmpty(x.CashRefundReferenceNumber));

                // حماية فهرس UQ_CashTransactions_Method_Account_Reference عند وجود مرجع
                RuleFor(x => x)
                    .MustAsync(async (cmd, ct) => !await _cashRepo.AnyAsync(
                        c => c.MethodId == cmd.CashRefundMethodId!.Value
                          && c.AccountId == cmd.CashRefundAccountId!.Value
                          && c.ReferenceNumber == cmd.CashRefundReferenceNumber!.Trim()
                          && c.IsActive))
                    .WithMessage("رقم المرجع المالي هذا مستخدم مسبقاً على نفس الحساب وطريقة الدفع.")
                    .When(x => x.CashRefundMethodId.HasValue
                            && x.CashRefundAccountId.HasValue
                            && !string.IsNullOrWhiteSpace(x.CashRefundReferenceNumber));

                RuleFor(x => x.Notes)
                    .MaximumLength(1000).WithMessage("الملاحظات يجب ألا تتجاوز 1000 حرف.")
                    .When(x => !string.IsNullOrEmpty(x.Notes));

                RuleFor(x => x.Items)
                    .NotEmpty().WithMessage("يجب تحديد صنف واحد على الأقل لإرجاعه.")
                    .Must(items => items.Select(i => i.DetailId).Distinct().Count() == items.Count)
                    .WithMessage("لا يمكن تكرار نفس سطر الفاتورة أكثر من مرة في نفس مرتجع المشتريات.");

                RuleForEach(x => x.Items).ChildRules(item =>
                {
                    item.RuleFor(i => i.DetailId).GreaterThan(0).WithMessage("رقم سطر الفاتورة غير صالح.");
                    item.RuleFor(i => i.ReasonTypeId).GreaterThan(0).WithMessage("يجب اختيار سبب الإرجاع.");
                    item.RuleFor(i => i.QuantityReturned).GreaterThan(0m).WithMessage("الكمية المرتجعة يجب أن تكون أكبر من الصفر.");
                });
            }
        }
    }
    
