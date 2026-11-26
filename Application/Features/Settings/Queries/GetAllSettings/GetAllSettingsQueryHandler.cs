using Application.Common.Models;
using Application.DTOs.Settings;
using Application.Interfaces.Persistence;
using Domain.Entities;
using MediatR;


namespace Application.Features.Syttings.Queries.GetAllSettings
{
    public class GetAllSettingsQueryHandler: IRequestHandler<GetAllSettingsQuery, Result<IReadOnlyList<SettingItemDto>>>
    {
        private readonly IGenericRepository<Setting> _settingRepo;

        public GetAllSettingsQueryHandler(IGenericRepository<Setting> settingRepo)
        {
            _settingRepo = settingRepo;
        }

        public async Task<Result<IReadOnlyList<SettingItemDto>>> Handle(GetAllSettingsQuery request,CancellationToken cancellationToken)
        {
            var settings = await _settingRepo.GetAllAsync(
                selector: s => new SettingItemDto(
                    s.SettingId,
                    s.SettingGroup,
                    s.SettingKey,
                    s.SettingValue,
                    s.DataType,
                    s.Description,
                    s.IsSystem,
                    s.LastModified
                ),
                predicate: s => s.IsActive,
                orderBy: q => q.OrderBy(s => s.SettingGroup).ThenBy(s => s.SettingId));

            return Result<IReadOnlyList<SettingItemDto>>.Success(settings,200,"تم جلب إعدادات النظام بنجاح.");
        }
    }
}
