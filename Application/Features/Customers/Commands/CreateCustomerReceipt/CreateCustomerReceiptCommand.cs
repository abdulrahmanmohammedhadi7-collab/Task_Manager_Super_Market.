

using Application.Common.Models;
using Application.DTOs;
using MediatR;

namespace Application.Features.Customers.Commands.CreateCustomerReceipt
{
   
    public sealed record CreateCustomerReceiptCommand(

        Guid IdempotencyKey,
        int PeriodId,          // الوردية الحالية
        int CustomerId,        // العميل الذي يسدد
        string? Notes,         // بيان السند (לمثال: دفعة من حساب شهر مارس)

        // الفلوس التي دفعها العميل الآن (قد تكون كاش وشبكة معاً)
        IReadOnlyList<ReceiptPaymentCommand> Payments,

        // (اختياري): إذا أراد العميل سداد פواتير محددة بالاسم، يرسل أرقامها هنا.
        // إذا أرسلها فارغة، הסيرفر סيقوم بتسديد أقدم فواتيره الآجلة آلياً (FIFO).
        IReadOnlyList<int>? SpecificInvoiceIdsToPay

    ) : IRequest<Result<string>>;

    public record ReceiptPaymentCommand(
        int MethodId,
        int AccountId,
        int CurrencyId,
        decimal Amount,
        string? ReferenceNumber
    );
}
