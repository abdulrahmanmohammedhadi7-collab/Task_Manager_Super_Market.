using Application.Interfaces;
using System.Security.Claims;

namespace API.Services;

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public int UserId
    {
        get
        {
            // نقرأ التوكن من الـ Request الحالي للمستخدم
            var userIdClaim = _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);

            // إذا لم يكن هناك توكن (مثلاً يوزر غير مسجل) نرجع 0
            return string.IsNullOrEmpty(userIdClaim) ? 0 : int.Parse(userIdClaim);
        }
    }

    public bool IsAuthenticated => UserId > 0;
}