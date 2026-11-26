

using Application.Common.Models;
using Application.DTOs.Periods;
using Application.Interfaces.Persistence;
using MediatR;

namespace Application.Features.Periods.Queries.GetCurrentOpenPeriod
{
    public class GetCurrentOpenPeriodQueryHandler
        : IRequestHandler<GetCurrentOpenPeriodQuery, Result<CurrentOpenPeriodDto?>>
    {
        private readonly IPeriodRepository _periodRepo;
        private readonly ICurrentUserService _user;

        public GetCurrentOpenPeriodQueryHandler(
            IPeriodRepository periodRepo,
            ICurrentUserService user)
        {
            _periodRepo = periodRepo;
            _user = user;
        }

        public async Task<Result<CurrentOpenPeriodDto?>> Handle(GetCurrentOpenPeriodQuery request,CancellationToken cancellationToken)
        {
          
            var currentPeriod = await _periodRepo.GetAsync(
                predicate: p => p.OpenedByUserId == _user.UserId && !p.IsClosed && p.IsActive,
                selector: p => new CurrentOpenPeriodDto(
                    p.PeriodId,
                    p.Name,
                    p.StartDate,
                    p.OpeningCashYer,
                    p.RegisterId,
                    p.Register.RegisterName,
                    p.Register.LocationId,
                    p.Register.Location.LocationName,
                    p.OpenedByUserId,
                    p.OpenedByUser.Username 
                ));

            return Result<CurrentOpenPeriodDto?>.Success(currentPeriod,200,"تم جلب بيانات الوردية المفتوحة بنجاح.");
        }
    }
}
