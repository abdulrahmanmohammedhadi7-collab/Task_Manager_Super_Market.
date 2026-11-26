using Application.Common.Models;
using Application.DTOs.TransferOrders;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using MediatR;

namespace Application.Features.TransferOrders.Queries.GetTransferOrdersPaged
{
    public class GetTransferOrdersPagedQueryHandler: IRequestHandler<GetTransferOrdersPagedQuery, Result<PagedResult<TransferOrderListItemDto>>>
    {
        private readonly ITransferOrderRepository _transferRepo;

        public GetTransferOrdersPagedQueryHandler(ITransferOrderRepository transferRepo)
        {
            _transferRepo = transferRepo;
        }

        public async Task<Result<PagedResult<TransferOrderListItemDto>>> Handle(GetTransferOrdersPagedQuery request,CancellationToken cancellationToken)
        {
            if (request.FromDate.HasValue && request.ToDate.HasValue && request.FromDate.Value.Date > request.ToDate.Value.Date)
            {
                return Result<PagedResult<TransferOrderListItemDto>>.Failure(
                    "تاريخ البداية (FromDate) يجب أن يكون قبل أو يساوي تاريخ النهاية (ToDate).", 400);
            }

            var pagedTransfers = await _transferRepo.GetTransferOrdersPagedAsync(
                searchTerm: request.SearchTerm,
                fromLocationId: request.FromLocationId,
                toLocationId: request.ToLocationId,
                createdByUserId: request.CreatedByUserId,
                fromDate: request.FromDate,
                toDate: request.ToDate,
                isActive: request.IsActive,
                pageNumber: request.PageNumber,
                pageSize: request.PageSize,
                cancellationToken: cancellationToken);

            return Result<PagedResult<TransferOrderListItemDto>>.Success( pagedTransfers,200,"تم جلب قائمة أذون التحويل المخزني بنجاح.");
        }
    }
}
