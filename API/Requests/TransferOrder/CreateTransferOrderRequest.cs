namespace API.Requests.TransferOrder
{
    public sealed record CreateTransferOrderItemRequest(int UnitId, decimal Quantity);

    public sealed record CreateTransferOrderRequest(
        Guid IdempotencyKey,
        int FromLocationId,
        int ToLocationId,
        string? Notes,
        IReadOnlyList<CreateTransferOrderItemRequest> Items
    );
}
