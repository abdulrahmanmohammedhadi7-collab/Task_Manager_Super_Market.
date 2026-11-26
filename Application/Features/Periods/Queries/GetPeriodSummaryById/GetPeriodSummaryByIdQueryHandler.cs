using Application.Common.Models;
using Application.DTOs.Periods;
using Application.Interfaces.Persistence;
using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.Features.Periods.Queries.GetPeriodSummaryById
{

    public class GetPeriodSummaryByIdQueryHandler
        : IRequestHandler<GetPeriodSummaryByIdQuery, Result<PeriodSummaryDto>>
    {
        private readonly IPeriodRepository _periodRepo;

        public GetPeriodSummaryByIdQueryHandler(IPeriodRepository periodRepo)
        {
            _periodRepo = periodRepo;
        }

        public async Task<Result<PeriodSummaryDto>> Handle(GetPeriodSummaryByIdQuery request,CancellationToken cancellationToken)
        {
            if (request.PeriodId <= 0)
                return Result<PeriodSummaryDto>.Failure("رقم الوردية غير صالح.", 400);

            var summary = await _periodRepo.GetPeriodSummaryByIdAsync(request.PeriodId, cancellationToken);

            if (summary == null)
                return Result<PeriodSummaryDto>.Failure("الوردية المطلوبة غير موجودة.", 404);

            return Result<PeriodSummaryDto>.Success(summary, 200, "تم جلب ملخص وتقرير الوردية بنجاح.");
        }
    }
}
