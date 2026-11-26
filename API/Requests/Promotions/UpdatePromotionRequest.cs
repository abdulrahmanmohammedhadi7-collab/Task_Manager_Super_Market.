namespace API.Requests.Promotions
{
    public sealed record UpdatePromotionRequest(
        string PromoName,
        DateTime StartDate,
        DateTime EndDate,
        int Priority
    );
}
