using Application.Common.Models;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace API.Controllers
{
    [ApiController]
    public abstract class BaseApiController : ControllerBase
    {
        // 🌟 الدالة الموحدة لكل مخرجات الـ API مع حماية Production وتسجيل أخطاء 500 في Serilog 🌟
        protected IActionResult HandleResult<T>(Result<T> result)
        {
            if (!result.IsSuccess)
            {
                string? clientMessage = result.ErrorMessage;

                if (result.StatusCode >= 500)
                {
                    var env = HttpContext?.RequestServices?.GetService<IHostEnvironment>();
                    var logger = HttpContext?.RequestServices?.GetService<ILogger<BaseApiController>>();
                    var userId = User?.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "Anonymous";

                    // 📝 تسجيل التفاصيل الحقيقية كاملة في ملف Serilog اليومي
                    logger?.LogError(
                        "Handled 500 Result on {Method} {Path} | UserId={UserId} | TraceId={TraceId} | Error={Error}",
                        HttpContext?.Request.Method,
                        HttpContext?.Request.Path,
                        userId,
                        HttpContext?.TraceIdentifier,
                        result.ErrorMessage);

                    // 🛡️ في بيئة Production فقط: إخفاء تفاصيل السيرفر/SQL عن المستخدم
                    if (env != null && !env.IsDevelopment())
                    {
                        clientMessage = "حدث خطأ غير متوقع في الخادم. يرجى مراجعة الدعم الفني.";
                    }
                }

                return StatusCode(result.StatusCode, new { Success = false, Message = clientMessage });
            }

            return StatusCode(result.StatusCode, new { Success = true, Data = result.Data, Message = result.Message });
        }
    }
}