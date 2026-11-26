using Application.Common.Models;
using Application.DTOs.Settings;
using MediatR;


namespace Application.Features.Syttings.Queries.GetAllSettings
{
    public sealed record GetAllSettingsQuery() : IRequest<Result<IReadOnlyList<SettingItemDto>>>;
}
