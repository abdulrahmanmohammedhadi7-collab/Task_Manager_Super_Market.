
namespace Application.DTOs
{
namespace Application.Features.Orders.DTOs
    {

        public record EnrichedItemDto(
            int UnitId,
            decimal Quantity,

            // بيانات من הדاتا ביز (مشتركة للخدمتين)
            int ProductID,
            int CategoryID,
            decimal SalePrice,
            decimal PiecesPerUnit,
            bool IsReturnable,
            int CurrencyID,
            int TaxClassID,
            string TaxCalculationType,
            decimal CurrentCost,

            // تُعبأ בواسطة خدمة العروض (PromotionService)
            decimal PromoDiscountBaseYER = 0,
            int? AppliedPromoID = null
        );
      
    }

}
