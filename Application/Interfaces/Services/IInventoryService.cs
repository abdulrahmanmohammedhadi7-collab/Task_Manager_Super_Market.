using Application.Common.Models;
using Application.DTOs.Orders;


namespace Application.Interfaces.Services
{
    public interface IInventoryService
    {
        // نستقبل رقم الفاتورة، الوردية، الكاشير، والسلة النهائية الموثوقة 
        Task<Result<bool>> DeductStockForSaleAsync(
            int orderId,
            int locationId,
            int cashierId,
            List<ProcessedOrderItem> soldItems);
    }
}
