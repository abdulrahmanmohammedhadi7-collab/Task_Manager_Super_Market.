using Application.Common.Models;
using Application.DTOs.Periods_Registers_Locations;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;


namespace Application.Features.Registers.Queries.GetRegisterById
{
    public class GetRegisterByIdQueryHandler: IRequestHandler<GetRegisterByIdQuery, Result<RegisterDetailsDto>>
    {
        private readonly IGenericRepository<Register> _registerRepo;

        public GetRegisterByIdQueryHandler(IGenericRepository<Register> registerRepo)
        {
            _registerRepo = registerRepo;
        }

        public async Task<Result<RegisterDetailsDto>> Handle(GetRegisterByIdQuery request,CancellationToken cancellationToken)
        {
            if (request.RegisterId <= 0)
                return Result<RegisterDetailsDto>.Failure("رقم جهاز الكاشير غير صالح.", 400);

            var register = await _registerRepo.GetAsync(
                predicate: r => r.RegisterId == request.RegisterId,
                selector: r => new RegisterDetailsDto(
                    r.RegisterId,
                    r.RegisterName,
                    r.LocationId,
                    r.Location.LocationName,
                    r.Location.IsActive,
                    r.IsActive,
                    r.Periods.Any(),
                    r.Periods
                        .Where(p => !p.IsClosed && p.IsActive)
                        .Select(p => new RegisterOpenPeriodInfoDto(
                            p.PeriodId,
                            p.Name,
                            p.OpenedByUserId,
                            p.OpenedByUser.Username,
                            p.StartDate))
                        .FirstOrDefault(),
                    r.CreatedAt,
                    r.CreatedBy,
                    r.LastModified,
                    r.UserModified,
                    r.DeactivatedByUserId,
                    r.DeactivatedDate
                ));

            if (register == null)
                return Result<RegisterDetailsDto>.Failure("جهاز الكاشير المطلوب غير موجود.", 404);

            return Result<RegisterDetailsDto>.Success(register,200,"تم جلب تفاصيل جهاز الكاشير بنجاح.");
        }
    }
}
