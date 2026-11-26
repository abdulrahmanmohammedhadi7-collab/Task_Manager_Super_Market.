using Application.Common.Models;
using Application.DTOs.Settings;
using MediatR;


namespace Application.Features.Syttings.Queries.GetPosSettings
{
    public sealed record GetPosSettingsQuery() : IRequest<Result<PosSettingsDto>>;
}
