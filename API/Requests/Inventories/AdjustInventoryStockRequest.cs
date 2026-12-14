namespace API.Requests.Inventories
{
    public sealed record AdjustInventoryStockRequest(
        int LocationId,
        int UnitId,
        decimal QuantityChange,
        int ReasonTypeId,
        string Notes);
}
