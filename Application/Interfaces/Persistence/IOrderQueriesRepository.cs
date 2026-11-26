using Application.DTOs.Application.Features.Orders.DTOs;
using Application.DTOs.Orders;
using Application.Features.Orders.Commands.CreateOrder;
using Application.Interfaces.Models;
using Domain.Entities;

namespace Application.Interfaces.Persistence
{
    public interface IOrderQueries
    {
        // دالة تجلب الأصناف מן الداتا بيز وتدمجها مع الكميات المطلوبة
        Task<List<EnrichedItemDto>> GetEnrichedItemsAsync(IEnumerable<CreateOrderDetailCommand> requestedItems);
        Task<OrderFullDetailsDto?> GetOrderFullDetailsAsync(int? orderId, string? receiptNumber, CancellationToken cancellationToken = default);

        Task<PagedResult<OrderListItemDto>> GetOrdersPagedAsync(
              string? searchTerm,          // للبحث برقم الفاتورة (INV-...) أو اسم العميل أو رقم هاتفه
              int? periodId,               // لفلترة فواتير وردية معينة (مهم جداً للكاشير!)
              int? locationId,             // لفلترة فواتير فرع/معرض معين
              int? customerId,             // لفلترة فواتير عميل محدد
              int? paymentStatusId,        // لفلترة الفواتير (1 = المدفوعة، 2 = الآجلة، 3 = الجزئية)
              int? cashierUserId,          // لفلترة فواتير كاشير معين (مهم جداً للكاشير!)
              DateTime? fromDate,          // من تاريخ
              DateTime? toDate,            // إلى تاريخ
              bool? isActive,              // حالة الفاتورة
              int pageNumber,
              int pageSize,
              CancellationToken cancellationToken = default);

        Task<OrderReturnFullDetailsDto?> GetOrderReturnFullDetailsAsync(int? returnId, string? returnNumber, CancellationToken cancellationToken = default);
        Task<PagedResult<OrderReturnListItemDto>> GetOrderReturnsPagedAsync(
               string? searchTerm,
               int? originalOrderId,
               int? periodId,
               int? locationId,
               int? customerId,
               int? refundStatusId,
               int? cashierUserId,
               DateTime? fromDate,
               DateTime? toDate,
               bool? isActive,
               int pageNumber,
              int pageSize,
    CancellationToken cancellationToken = default);
    }
}
