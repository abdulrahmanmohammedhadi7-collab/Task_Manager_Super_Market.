using Application.Common.Models;
using MediatR;


namespace Application.Features.Orders.Commands.CancelOrder
{
    public sealed record CancelOrderCommand(int OrderId,string? Reason = null) : IRequest<Result<bool>>;
}
