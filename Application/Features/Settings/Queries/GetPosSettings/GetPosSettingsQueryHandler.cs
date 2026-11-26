using Application.Common.Models;
using Application.DTOs.Settings;
using Application.Interfaces.Services;
using Domain.Constants;
using MediatR;


namespace Application.Features.Syttings.Queries.GetPosSettings
{
    public class GetPosSettingsQueryHandler: IRequestHandler<GetPosSettingsQuery, Result<PosSettingsDto>>
    {
        private readonly ISettingsCacheService _settingsCache;

        public GetPosSettingsQueryHandler(ISettingsCacheService settingsCache)
        {
            _settingsCache = settingsCache;
        }

        public async Task<Result<PosSettingsDto>> Handle(GetPosSettingsQuery request,CancellationToken cancellationToken)
        {
            var dto = new PosSettingsDto(
                StoreName: await _settingsCache.GetStringAsync(SettingKeys.StoreName, "السوبرماركت", cancellationToken),
                StorePhone: await _settingsCache.GetStringAsync(SettingKeys.StorePhone, "", cancellationToken),
                StoreAddress: await _settingsCache.GetStringAsync(SettingKeys.StoreAddress, "", cancellationToken),
                ReceiptFooter: await _settingsCache.GetStringAsync(SettingKeys.ReceiptFooter, "", cancellationToken),
                MaxReturnDays: await _settingsCache.GetIntAsync(SettingKeys.MaxReturnDays, 7, cancellationToken),
                EnableRounding100: await _settingsCache.GetBoolAsync(SettingKeys.EnableRounding100, true, cancellationToken),
                BlindShiftClose: await _settingsCache.GetBoolAsync(SettingKeys.BlindShiftClose, true, cancellationToken)
            );

            return Result<PosSettingsDto>.Success(dto, 200, "تم جلب إعدادات نقطة البيع بنجاح.");
        }
    }
}
