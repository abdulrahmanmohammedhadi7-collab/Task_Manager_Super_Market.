using Application.Common.Models;
using MediatR;

namespace Application.Features.Syttings.Commands.UpdateSettings
{
    public sealed record UpdateSettingsCommand(IReadOnlyList<SettingUpdateItemCommand> Items) : IRequest<Result<bool>>;

    public sealed record SettingUpdateItemCommand(
        string SettingKey,
        string SettingValue,
        string? Description = null
    );

 
}
