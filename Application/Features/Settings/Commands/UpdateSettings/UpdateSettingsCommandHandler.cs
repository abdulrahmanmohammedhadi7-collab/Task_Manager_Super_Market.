using Application.Common.Models;
using Application.Interfaces.Persistence;
using Application.Interfaces.Services;
using Domain.Constants;
using Domain.Entities;
using MediatR;
using System.Globalization;

namespace Application.Features.Syttings.Commands.UpdateSettings
{
    public class UpdateSettingsCommandHandler : IRequestHandler<UpdateSettingsCommand, Result<bool>>
    {
        private readonly IGenericRepository<Setting> _settingRepo;
        private readonly ISettingsCacheService _settingsCache;
        private readonly ICurrentUserService _user;
        private readonly IDateTimeProvider _dateTime;


        public UpdateSettingsCommandHandler(
            IGenericRepository<Setting> settingRepo,
            ISettingsCacheService settingsCache,
            ICurrentUserService user,
            IDateTimeProvider dateTime)
        {
            _settingRepo = settingRepo;
            _settingsCache = settingsCache;
            _user = user;
            _dateTime = dateTime;
        }

        public async Task<Result<bool>> Handle(UpdateSettingsCommand request, CancellationToken cancellationToken)
        {
            if(_user.UserId <= 0 )
                return Result<bool>.Failure("المستخدم غير مصرح له.", 403);

            var requestedKeys = request.Items
                .Select(i => i.SettingKey.Trim().ToUpperInvariant())
                .ToList();

            // جلب الصفوف المطلوبة متتبعة للتعديل
            var dbSettings = await _settingRepo.GetListTrackedAsync(
                s => requestedKeys.Contains(s.SettingKey) && s.IsActive);

            var dbMap = dbSettings.ToDictionary(s => s.SettingKey, StringComparer.OrdinalIgnoreCase);

            DateTime now = _dateTime.Now;

            foreach (var item in request.Items)
            {
                string key = item.SettingKey.Trim().ToUpperInvariant();
                string cleanValue = item.SettingValue.Trim();

                if (!dbMap.TryGetValue(key, out var setting))
                    return Result<bool>.Failure($"الإعداد '{key}' غير موجود أو معطّل.", 404);

                // فحص تطابق القيمة مع نوع البيانات DataType
                string? typeError = ValidateValueByDataType(setting.SettingKey, setting.DataType, cleanValue);
                if (typeError != null)
                    return Result<bool>.Failure(typeError, 400);

                // توحيد قيم الـ BOOLEAN لتكون lowercase ("true" / "false")
                if (setting.DataType == SettingDataTypes.Boolean)
                    cleanValue = cleanValue.ToLowerInvariant();

                setting.SettingValue = cleanValue;

                if (item.Description != null)
                    setting.Description = string.IsNullOrWhiteSpace(item.Description) ? null : item.Description.Trim();

                setting.LastModified = now;
                setting.UserModified = _user.UserId;
            }

            await _settingRepo.SaveChangesAsync();

            // مسح الكاش فوراً لكي تقرأ الشاشات والخدمات القيم الجديدة
            _settingsCache.ClearCache();

            return Result<bool>.Success(true, 200, "تم حفظ وتحديث الإعدادات بنجاح.");
        }

        private static string? ValidateValueByDataType(string key, string dataType, string value)
        {
            switch (dataType)
            {
                case SettingDataTypes.Int:
                    if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int intVal) || intVal < 0)
                        return $"قيمة الإعداد '{key}' يجب أن تكون رقماً صحيحاً غير سالب.";
                    break;

                case SettingDataTypes.Decimal:
                    if (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal decVal) || decVal < 0m)
                        return $"قيمة الإعداد '{key}' يجب أن تكون رقماً عشرياً غير سالب.";
                    break;

                case SettingDataTypes.Boolean:
                    if (!string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(value, "false", StringComparison.OrdinalIgnoreCase))
                        return $"قيمة الإعداد '{key}' يجب أن تكون true أو false فقط.";
                    break;
            }

            return null;
        }
    }
}
