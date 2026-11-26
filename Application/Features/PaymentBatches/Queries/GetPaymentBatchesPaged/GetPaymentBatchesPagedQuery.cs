using Application.Common.Models;
using Application.DTOs.PaymentBatches;
using Application.Interfaces.Models;
using MediatR;


namespace Application.Features.PaymentBatches.Queries.GetPaymentBatchesPaged
{
    public sealed record GetPaymentBatchesPagedQuery(
        string? BatchType = null,
        int? CustomerId = null,
        int? SupplierId = null,
        int? PeriodId = null,
        DateTime? FromDate = null,
        DateTime? ToDate = null,
        bool? IsActive = true,
        int PageNumber = 1,
        int PageSize = 20
    ) : IRequest<Result<PagedResult<PaymentBatchListItemDto>>>;
}
