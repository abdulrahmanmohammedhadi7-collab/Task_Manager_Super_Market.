

using Application.Common.Models;
using Application.DTOs.TransferOrders;
using Application.Interfaces.Models;
using MediatR;

namespace Application.Features.TransferOrders.Queries.GetTransferOrdersPaged
{
    public sealed record GetTransferOrdersPagedQuery(
        string? SearchTerm = null,
        int? FromLocationId = null,
        int? ToLocationId = null,
        int? CreatedByUserId = null,
        DateTime? FromDate = null,
        DateTime? ToDate = null,
        bool? IsActive = true,
        int PageNumber = 1,
        int PageSize = 20
    ) : IRequest<Result<PagedResult<TransferOrderListItemDto>>>;
}
