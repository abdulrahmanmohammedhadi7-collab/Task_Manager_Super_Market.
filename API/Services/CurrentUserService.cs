using Application.Interfaces.Persistence;
using System.Security.Claims;

namespace API.Services;

public class CurrentUserService : ICurrentUserService
{
    // أداة مدمجة في دوت نت توفر لنا وصولاً مباشراً إلى طلب הـ HTTP الحالي (بما فيه الـ Headers والتوكن).

    private readonly IHttpContextAccessor _httpContextAccessor;


    // المُنشئ (Constructor): نطلب من السيرفر أن يحقن  هذه الأداة عند إنشاء نسخة من هذا الكلاس.
    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    // خاصية (Property) تُرجع رقم المستخدم الحالي كلما تم استدعاؤها من أي مكان في النظام.
    public int UserId
    {
        get
        {
            // 1. اذهب إلى الـ HttpContext (الذاكرة المؤقتة للطلب الحالي).
            // 2. اذهب إلى הـ User (بطاقة الهوية التي فكّها السيرفر من التوكن).
            // 3. ابحث في جيوب البطاقة (FindFirstValue) عن جيب اسمه 'NameIdentifier'.

            var userIdClaim = _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);

            // إذا كان الجيب فارغاً (المستخدم لم يرسل توكن، أو التوكن غير صالح) 
            // ⬅️ نرجع الرقم 0 (لأن int لا يقبل null).
            // إذا وجدنا رقماً (مثلاً "5" كنص) ⬅️ نحوله إلى رقم صحيح (int) ונرجعه.

            return string.IsNullOrEmpty(userIdClaim) ? 0 : int.Parse(userIdClaim);
        }
    }

    public bool IsAuthenticated => UserId > 0;
    public bool HasRole(string roleName)
    {
        return _httpContextAccessor.HttpContext?.User?.IsInRole(roleName) ?? false;
    }
    public bool HasPermission(string permissionCode)
    {
        if (string.IsNullOrWhiteSpace(permissionCode))
            return false;

        // يطابق تماماً Claim("Permission", permission) في JwtProvider
        // واستخدام StringComparison.OrdinalIgnoreCase يحميك حتى لو اختلف حرف كبير/صغير
        return _httpContextAccessor.HttpContext?.User?.Claims
            .Any(c => c.Type == "Permission" &&
                      string.Equals(c.Value, permissionCode, StringComparison.OrdinalIgnoreCase)) ?? false;
    }
}