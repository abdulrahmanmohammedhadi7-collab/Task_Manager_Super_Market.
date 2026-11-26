using Application.Common.Models;
using MediatR;

namespace Application.Features.Orders.OrderReturns.Commands.CancelOrderReturn
{
    public sealed record CancelOrderReturnCommand(int ReturnId,string? Reason = null) : IRequest<Result<bool>>;
}
