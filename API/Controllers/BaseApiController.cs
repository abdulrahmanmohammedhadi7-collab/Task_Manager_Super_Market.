using Application.Common.Models; // مسار الـ Result<T> الخاص بك
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [ApiController] // هكذا לא تضطر لكتابتها في كل كنترولر
    public abstract class BaseApiController : ControllerBase
    {
        // 🌟 الدالة السحرية الموحدة لכל מخرجات הـ API 🌟
        protected IActionResult HandleResult<T>(Result<T> result)
        {
            if (!result.IsSuccess)
            {
                // إرجاع خطأ עם הـ Status Code القادم من الـ Result (مثلاً 400 أو 404)
                return StatusCode(result.StatusCode, new { Success = false, Message = result.ErrorMessage });
            }

            // إرجاع نجاح עם البيانات 
            return StatusCode(result.StatusCode, new { Success = true, Data = result.Data, Message = result.Message });
        }
    }
}