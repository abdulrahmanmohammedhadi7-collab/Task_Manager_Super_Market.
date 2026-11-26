using Application.Interfaces.Persistence;
using Domain.Constants;
using Domain.Entities;
using FluentValidation;

namespace Application.Features.PurchaseInvoices.Commands.CreatePurchaseInvoice
{
    public class CreatePurchaseInvoiceValidator : AbstractValidator<CreatePurchaseInvoiceCommand>
    {
        private readonly IGenericRepository<PurchaseInvoice> _invoiceRepo;
        private readonly IGenericRepository<CashTransaction> _cashRepo;

        public CreatePurchaseInvoiceValidator(
            IPurchaseInvoiceRepository invoiceRepo,
            IGenericRepository<CashTransaction> cashRepo)
        {
            _invoiceRepo = invoiceRepo;
            _cashRepo = cashRepo;

            CascadeMode = CascadeMode.StopOnFirstFailure;

            RuleFor(x => x.IdempotencyKey)
                .NotEmpty().WithMessage("مفتاح منع التكرار (IdempotencyKey) مطلوب.");

            RuleFor(x => x.InvoiceTypeId)
                .GreaterThan(0).WithMessage("نوع فاتورة المشتريات غير صالح.");

            RuleFor(x => x.SupplierId)
                .GreaterThan(0).WithMessage("يجب اختيار مورد صالح.");

            RuleFor(x => x.LocationId)
                .GreaterThan(0).WithMessage("يجب اختيار موقع/مخزن الاستلام.");

            RuleFor(x => x.CurrencyId)
                .GreaterThan(0).WithMessage("يجب اختيار عملة الفاتورة.");

            RuleFor(x => x.ExchangeRate)
                .GreaterThan(0m).WithMessage("سعر الصرف يجب أن يكون أكبر من الصفر.")
                .When(x => x.ExchangeRate.HasValue);

            RuleFor(x => x)
                .Must(x => !x.ExchangeRate.HasValue || x.ExchangeRate.Value == 1m)
                .WithMessage("سعر الصرف للعملة الأساسية (اليمني) يجب أن يكون 1.")
                .When(x => x.CurrencyId == CurrencyConsts.YER);

            RuleFor(x => x.SupplierInvoiceNo)
                .MaximumLength(50).WithMessage("رقم فاتورة المورد يجب ألا يتجاوز 50 حرفاً.")
                .Must(no => no != null && !no.Contains("  ")).WithMessage("رقم فاتورة المورد لا يجب أن يحتوي على مسافات مزدوجة.")
                .When(x => !string.IsNullOrWhiteSpace(x.SupplierInvoiceNo));

            // فحص عدم تكرار رقم فاتورة المورد لنفس المورد في فواتير فعالة (UQ_PurchaseInvoice_SupplierNo)
            RuleFor(x => x)
                .MustAsync(async (cmd, ct) => !await _invoiceRepo.AnyAsync(
                    i => i.SupplierId == cmd.SupplierId
                      && i.SupplierInvoiceNo == cmd.SupplierInvoiceNo!.Trim()
                      && i.IsActive))
                .WithMessage("رقم فاتورة المورد مسجل مسبقاً لهذا المورد في فاتورة فعالة.")
                .When(x => x.SupplierId > 0 && !string.IsNullOrWhiteSpace(x.SupplierInvoiceNo));

            RuleFor(x => x.Notes)
                .MaximumLength(1000).WithMessage("الملاحظات يجب ألا تتجاوز 1000 حرف.")
                .When(x => !string.IsNullOrEmpty(x.Notes));

            // فحص الأصناف ومنع تكرار نفس (الوحدة + تاريخ الانتهاء) في نفس الفاتورة
            RuleFor(x => x.Items)
                .NotEmpty().WithMessage("يجب إضافة صنف واحد على الأقل في فاتورة المشتريات.")
                .Must(items => items.Select(i => (i.UnitId, i.ExpiryDate)).Distinct().Count() == items.Count)
                .WithMessage("لا يمكن تكرار نفس وحدة الصنف بنفس تاريخ الانتهاء في نفس الفاتورة.");

            RuleForEach(x => x.Items).ChildRules(item =>
            {
                item.RuleFor(i => i.UnitId).GreaterThan(0).WithMessage("رقم الوحدة غير صالح.");
                item.RuleFor(i => i.Quantity).GreaterThan(0m).WithMessage("الكمية المشتراة يجب أن تكون أكبر من الصفر.");
                item.RuleFor(i => i.BonusQuantity).GreaterThanOrEqualTo(0m).WithMessage("كمية البونص لا يمكن أن تكون سالبة.");
                item.RuleFor(i => i.UnitPrice).GreaterThanOrEqualTo(0m).WithMessage("سعر الشراء لا يمكن أن يكون سالباً.");
                item.RuleFor(i => i.TaxPercentage).InclusiveBetween(0m, 100m).WithMessage("نسبة الضريبة يجب أن تكون بين 0 و 100.");
                item.RuleFor(i => i.DiscountAmount)
                    .GreaterThanOrEqualTo(0m).WithMessage("الخصم لا يمكن أن يكون سالباً.")
                    .Must((dto, discount) => discount <= (dto.Quantity * dto.UnitPrice))
                    .WithMessage("خصم السطر لا يمكن أن يتجاوز إجمالي قيمة السطر.");
            });

            // فحص الدفعات الفورية ومنع تكرار أرقام المراجع (UQ_CashTransactions_Method_Account_Reference)
            When(x => x.Payments != null && x.Payments.Count > 0, () =>
            {
                RuleFor(x => x.Payments!)
                    .Must(payments =>
                    {
                        var withRef = payments
                            .Where(p => !string.IsNullOrWhiteSpace(p.ReferenceNumber))
                            .Select(p => (p.MethodId, p.AccountId, Ref: p.ReferenceNumber!.Trim()))
                            .ToList();
                        return withRef.Distinct().Count() == withRef.Count;
                    })
                    .WithMessage("لا يمكن تكرار نفس رقم المرجع لنفس الحساب وطريقة الدفع في نفس الطلب.");

                RuleForEach(x => x.Payments!).ChildRules(pay =>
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
            });
        }
    }




    }

