using API.Requests.Settings;
using Application.Features.Syttings.Commands.UpdateSettings;
using Application.Features.Syttings.Queries.GetAllSettings;
using Application.Features.Syttings.Queries.GetPosSettings;
using Azure.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [Route("api/[controller]")]

    public class SettingsController : BaseApiController
    {
        private readonly IMediator _mediator;
        public SettingsController(IMediator mediator) => _mediator = mediator;

        // 1. تحديث الإعدادات (يدعم تعديل قيمة واحدة أو مجموعة قيم دفعة واحدة)
        [HttpPut]
        [Authorize(Policy = "UPDATE_SETTINGS")]
        public async Task<IActionResult> UpdateSettings([FromBody] UpdateSettingsRequest request,CancellationToken cancellationToken)
        {
            var items = request.Items
                   .Select(i => new SettingUpdateItemCommand(
                        i.SettingKey,
                        i.SettingValue,
                        i.Description))
                        .ToList();

            var command = new UpdateSettingsCommand(items);
            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

  
    // 2. جلب كل الإعدادات لشاشة الإدارة
    [HttpGet]
        [Authorize(Policy = "VIEW_SETTINGS")]
        public async Task<IActionResult> GetAllSettings(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetAllSettingsQuery(), cancellationToken);
            return HandleResult(result);
        }

        // 3. جلب إعدادات الطباعة ونقطة البيع للكاشير (من الكاش)
        [HttpGet("pos")]
        [Authorize(Policy = "OPEN_PERIOD")] // أي كاشير يفتح شاشة البيع يحتاجها للطباعة
        public async Task<IActionResult> GetPosSettings(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetPosSettingsQuery(), cancellationToken);
            return HandleResult(result);
        }

      
    }
}
