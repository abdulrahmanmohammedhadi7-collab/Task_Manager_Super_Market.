using Application.Common.Models;
using Application.DTOs.Orders;
using Application.Interfaces.Models;
using MediatR;


namespace Application.Features.Orders.OrderReturns.Queries.GetOrderReturnsPaged
{
    public sealed record GetOrderReturnsPagedQuery(
     string? SearchTerm = null,
     int? OriginalOrderId = null,
     int? PeriodId = null,
     int? LocationId = null,
     int? CustomerId = null,
     int? RefundStatusId = null,
     int? CashierUserId = null,
     DateTime? FromDate = null,
     DateTime? ToDate = null,
     bool? IsActive = true,
     int PageNumber = 1,
     int PageSize = 20
 ) : IRequest<Result<PagedResult<OrderReturnListItemDto>>>;
}
