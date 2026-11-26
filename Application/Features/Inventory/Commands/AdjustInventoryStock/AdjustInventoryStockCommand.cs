

using Application.Common.Models;
using MediatR;

namespace Application.Features.Inventory.Commands.AdjustInventoryStock
{
    public sealed record AdjustInventoryStockCommand(
        int LocationId,             // الموقع/المخزن الذي يتم جرده
        int UnitId,                 // وحدة المنتج (حبة أو كرتون)
        decimal QuantityChange,     // موجب (+) لزيادة جردية، سالب (-) لعجز أو إتلاف تالف
        int ReasonTypeId,           // سبب من InventoryReasons (يُفحص أن IsAdjustmentAllowed == true)
        string Notes                // السبب/رقم محضر الجرد أو الإتلاف (إلزامي للرقابة)
    ) : IRequest<Result<decimal>>;  // يرجع الرصيد الجديد بعد التسوية (بالحبات)
}
