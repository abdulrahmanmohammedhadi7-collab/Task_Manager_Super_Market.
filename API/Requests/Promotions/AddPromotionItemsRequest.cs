namespace API.Requests.Promotions
{
    public sealed record AddPromotionItemsRequest(IReadOnlyList<int> TargetItemIds);

}
