using Application.Common.Models;
using Application.DTOs.Orders;
using MediatR;



namespace Application.Features.Orders.OrderReturns.Queries.GetOrderReturnDetails
{
    public sealed record GetOrderReturnDetailsQuery(int? ReturnId = null,string? ReturnNumber = null) : IRequest<Result<OrderReturnFullDetailsDto>>;
}
