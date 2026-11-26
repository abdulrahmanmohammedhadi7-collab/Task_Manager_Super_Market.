using Application.Common.Models;
using MediatR;

namespace Application.Features.TransferOrders.Commands.CreateTransferOrder
{
    public sealed record CreateTransferOrderCommand(
        Guid IdempotencyKey,
        int FromLocationId,
        int ToLocationId,
        string? Notes,
        IReadOnlyList<CreateTransferOrderItemCommand> Items
    ) : IRequest<Result<string>>;

    public sealed record CreateTransferOrderItemCommand(
      int UnitId,
      decimal Quantity
  );
}
