using API.Requests.Periods_Registers;
using Application.Features.Periods.Commands.ClosePeriod;
using Application.Features.Periods.Commands.DeactivatePeriod;
using Application.Features.Periods.Commands.OpenNewPeriod;
using Application.Features.Periods.Queries.GetCurrentOpenPeriod;
using Application.Features.Periods.Queries.GetPeriodsPaged;
using Application.Features.Periods.Queries.GetPeriodSummaryById;
using Domain.Constants;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{

    [Route("api/[controller]")]

    public class PeriodsController : BaseApiController
    {
        private readonly IMediator _mediator;
        public PeriodsController(IMediator mediator) => _mediator = mediator;

        // 1. فتح وردية جديدة
        [HttpPost("open")]
        [Authorize(Policy = "OPEN_PERIOD")]
        public async Task<IActionResult> OpenPeriod([FromBody] OpenPeriodRequest request, CancellationToken cancellationToken)
        {
            var command = new OpenPeriodCommand(request.RegisterId, request.Name, request.OpeningCashYER);
            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        // 2. إغلاق وردية وتسوية الصندوق (الإغلاق لوردية غيره محمي بـ FORCE_CLOSE_PERIOD داخل الهاندلر)
        [HttpPost("{id:int}/close")]
        [Authorize(Policy = "CLOSE_PERIOD")]
        public async Task<IActionResult> ClosePeriod(int id, [FromBody] ClosePeriodRequest request, CancellationToken cancellationToken)
        {
            var command = new ClosePeriodCommand(id, request.ActualCashYER, request.ClosingNotes);
            var result = await _mediator.Send(command, cancellationToken);
            return HandleResult(result);
        }

        // 3. تعطيل وردية خاطئة فارغة (للمدير فقط)
        [HttpPut("{id:int}/deactivate")]
        [Authorize(Policy = "DEACTIVAT_PERIOD")]
        public async Task<IActionResult> DeactivatePeriod(int id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new DeactivatePeriodCommand(id), cancellationToken);
            return HandleResult(result);
        }

        // 4. جلب الوردية المفتوحة الحالية للكاشير
        [HttpGet("current")]
        [Authorize(Policy = "OPEN_PERIOD")]
        public async Task<IActionResult> GetCurrentOpenPeriod(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetCurrentOpenPeriodQuery(), cancellationToken);
            return HandleResult(result);
        }

        // 5. جلب سجل الورديات مع الفلترة والترقيم (للإدارة والمحاسب)
        [HttpGet]
        [Authorize(Policy = "VIEW_ALL_PERIODS")]
        public async Task<IActionResult> GetPeriodsPaged([FromQuery] GetPeriodsPagedQuery query, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(query, cancellationToken);
            return HandleResult(result);
        }

        // 3. جلب تقرير الوردية الشامل (X-Report / Z-Report)
        [HttpGet("{id:int}/summary")]
        [Authorize(Policy = "VIEW_PERIOD_SUMMARY")]
        public async Task<IActionResult> GetPeriodSummaryById(int id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetPeriodSummaryByIdQuery(id), cancellationToken);
            return HandleResult(result);
        }


    }


}