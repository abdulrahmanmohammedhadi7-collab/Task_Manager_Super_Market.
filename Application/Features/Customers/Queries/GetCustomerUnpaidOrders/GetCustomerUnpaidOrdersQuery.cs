using Application.Common.Models;
using Application.DTOs.Customers;
using Application.DTOs.Orders;
using MediatR;


namespace Application.Features.Customers.Queries.GetCustomerUnpaidOrders
{
    // 1. הـ Query 
    public sealed record GetCustomerUnpaidOrdersQuery(int CustomerId) : IRequest<Result<CustomerUnpaidSummaryDto>>;
}
