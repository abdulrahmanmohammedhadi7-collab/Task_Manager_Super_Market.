using Application.Common.Models;
using Application.DTOs.Periods;
using Application.Interfaces.Models;
using Application.Interfaces.Persistence;
using Domain.Constants;
using MediatR;


namespace Application.Features.Periods.Queries.GetPeriodsPaged
{
    public class GetPeriodsPagedQueryHandler : IRequestHandler<GetPeriodsPagedQuery, Result<PagedResult<PeriodListItemDto>>>
    {
        private readonly IPeriodRepository _periodRepo;

        public GetPeriodsPagedQueryHandler(IPeriodRepository periodRepo)
        {
            _periodRepo = periodRepo;
        }

        public async Task<Result<PagedResult<PeriodListItemDto>>> Handle(GetPeriodsPagedQuery request, CancellationToken cancellationToken)
        {
            if (request.FromDate.HasValue && request.ToDate.HasValue && request.FromDate.Value.Date > request.ToDate.Value.Date)
            {
                return Result<PagedResult<PeriodListItemDto>>.Failure(
                    "تاريخ البداية (FromDate) يجب أن يكون قبل أو يساوي تاريخ النهاية (ToDate).", 400);
            }

            var pagedPeriods = await _periodRepo.GetPeriodsPagedAsync(
                searchTerm: request.SearchTerm,
                registerId: request.RegisterId,
                locationId: request.LocationId,
                openedByUserId: request.OpenedByUserId,
                isClosed: request.IsClosed,
                hasDifference: request.HasDifference,
                fromDate: request.FromDate,
                toDate: request.ToDate,
                isActive: request.IsActive,
                pageNumber: request.PageNumber,
                pageSize: request.PageSize,
                cancellationToken: cancellationToken);

            return Result<PagedResult<PeriodListItemDto>>.Success(
                pagedPeriods,
                200,
                "تم جلب قائمة الورديات بنجاح.");
        }
    }
}