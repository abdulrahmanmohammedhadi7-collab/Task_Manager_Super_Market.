

using Application.Common.Models;
using MediatR;

namespace Application.Features.TransferOrders.Commands.CancelTransferOrder
{
    public sealed record CancelTransferOrderCommand(int TransferId,string? Reason = null) : IRequest<Result<bool>>;
}
