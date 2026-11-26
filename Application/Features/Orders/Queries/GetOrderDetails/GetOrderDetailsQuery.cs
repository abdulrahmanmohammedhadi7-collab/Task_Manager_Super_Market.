using Application.Common.Models;
using Application.DTOs.Orders;
using MediatR;


namespace Application.Features.Orders.Queries.GetOrderById
{
    // 1. الـ Query
    public sealed record GetOrderDetailsQuery(int? OrderId = null, string? ReceiptNumber = null) : IRequest<Result<OrderFullDetailsDto>>;
}
