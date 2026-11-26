

using Application.Common.Models;
using Application.DTOs.Orders;
using Application.Interfaces.Models;
using MediatR;

namespace Application.Features.Orders.Queries.GetOrdersPaged
{
    public sealed record GetOrdersPagedQuery(
     string? SearchTerm = null,
     int? PeriodId = null,
     int? LocationId = null,
     int? CustomerId = null,
     int? PaymentStatusId = null,
     int? CashierUserId = null, // 👈 تم تصحيح الحرف الأول لـ PascalCase
     DateTime? FromDate = null,
     DateTime? ToDate = null,
     bool? IsActive = true,
     int PageNumber = 1,
     int PageSize = 20
 ) : IRequest<Result<PagedResult<OrderListItemDto>>>;


}
