using Application.Common.Models;
using MediatR;

namespace Application.Features.Orders.OrderReturns.Commands.CreateOrderReturn
{
    // تفاصيل كل صنف مرتجع
    public record OrderReturnItemCommand(
        int OrderDetailId,
        decimal QuantityReturned,
        decimal DamagedQuantity,
        int ReasonTypeId
    );

    // الأمر الرئيسي لإنشاء مرتجع مبيعات
    public sealed record CreateOrderReturnCommand(
        Guid IdempotencyKey,
        int OriginalOrderId,        // رقم الفاتورة الأصلية المراد الإرجاع منها
        int PeriodId,               // رقم الوردية الحالية
        string? Notes,
        IReadOnlyList<OrderReturnItemCommand> Items
) : IRequest<Result<string>>;
}
