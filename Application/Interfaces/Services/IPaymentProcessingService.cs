using Application.Common.Models;
using Application.DTOs.Orders;
using Application.Features.Orders.Commands.CreateOrder;

namespace Application.Interfaces.Services
{
    public interface IPaymentProcessingService
    {
        // الخدمة تستلم: رقم الفاتورة، قيمتها، الفلوس المدفوعة، بيانات הوردية والكاشير والعميل.
        Task<Result<PaymentProcessingResult>> ProcessPaymentsAsync(
            int orderId,
            decimal totalOrderAmountYER,
            IReadOnlyList<CreateOrderPaymentCommand>? payments,
            int periodId,
            int cashierId,
            int? customerId, string notes,
        Dictionary<int, decimal> activeExchangeRates);
    }
}
