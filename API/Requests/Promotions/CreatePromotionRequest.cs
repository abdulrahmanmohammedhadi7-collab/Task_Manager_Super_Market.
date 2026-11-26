namespace API.Requests.Promotions
{
    public sealed record CreatePromotionRequest(
     string PromoName,
     int PromoTypeId,
     int TargetId,
     DateTime StartDate,
     DateTime EndDate,
     int Priority,
     IReadOnlyList<PromotionRuleRequest> Rules,
     IReadOnlyList<int> TargetItemIds
 );

}
