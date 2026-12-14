using Application.Common.Models;
using Application.DTOs.Periods_Registers_Locations;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;


namespace Application.Features.Registers.Queries.GetRegisters
{
    public class GetRegistersQueryHandler: IRequestHandler<GetRegistersQuery, Result<IReadOnlyList<RegisterListItemDto>>>
    {
        private readonly IGenericRepository<Register> _registerRepo;

        public GetRegistersQueryHandler(IGenericRepository<Register> registerRepo)
        {
            _registerRepo = registerRepo;
        }

        public async Task<Result<IReadOnlyList<RegisterListItemDto>>> Handle( GetRegistersQuery request,CancellationToken cancellationToken)
        {
            var registers = await _registerRepo.GetAllAsync(
                // إذا تم تحديد موقع، نجلب أجهزته فقط
                predicate: r => !request.LocationId.HasValue ||
                                r.LocationId == request.LocationId.Value,

                // تحديد البيانات المطلوبة للإرجاع
                selector: r => new RegisterListItemDto(
                    r.RegisterId,
                    r.RegisterName,
                    r.LocationId,
                    r.Location.LocationName,
                    r.Location.IsActive,
                    r.IsActive,
                    r.Periods
                        .Where(p => !p.IsClosed && p.IsActive)
                        .Select(p => new RegisterOpenPeriodInfoDto(
                            p.PeriodId,
                            p.Name,
                            p.OpenedByUserId,
                            p.OpenedByUser.Username,
                            p.StartDate))
                        .FirstOrDefault()
                ),

                // ترتيب النتائج حسب الموقع ثم اسم الجهاز
                orderBy: q => q.OrderBy(r => r.Location.LocationName)
                               .ThenBy(r => r.RegisterName)
            );

            return Result<IReadOnlyList<RegisterListItemDto>>.Success(registers,200,"تم جلب قائمة أجهزة الكاشير بنجاح."
            );
        }
    }
}
