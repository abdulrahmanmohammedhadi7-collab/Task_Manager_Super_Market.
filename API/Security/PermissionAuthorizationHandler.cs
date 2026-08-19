using Microsoft.AspNetCore.Authorization;

namespace API.Security;

// 1️⃣ حارس البوابة (The Handler): هو الموظف الذي يفحص تذاكر الدخول
public class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    // context: يحتوي على التوكن المفكوك (بيانات المستخدم الحالي)
    // requirement: يحتوي على التذكرة/الصلاحية المطلوبة للدخول (مثلاً: "CREATE_PRODUCT")
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    { // 🌟 התعديل هنا: 
      // بدلاً من البحث بـ (Type == "Permission")، سنبحث فقط عن الـ (Value) في كل الجيوب المخصصة!
      // هذا يضمن أن السيرفر سيلتقط الصلاحية حتى لو قام دوت نت بتغيير اسم الـ Claim Type داخلياً.

        var hasPermission = context.User.Claims.Any(c =>
            // نتأكد أن القيمة تتطابق تماماً עם الـ Policy المطلوبة (مثل RESET_USER_PASSWORD)
            c.Value == requirement.Permission
            &&
            // نتأكد أننا نبحث في الـ Claims التي أنشأناها نحن (التي تنتهي بكلمة Permission)
            // לتجنب التداخل עם Claims النظام (مثل Roles أو Name)
            c.Type.EndsWith("Permission", StringComparison.OrdinalIgnoreCase));

        if (hasPermission)
        {
            context.Succeed(requirement); // 🟢 مسموح הדخول!
        }
        else
        {
            // يمكنك وضع نقطة תوقف (Breakpoint) هنا أثناء הـ Debug 
            // لترى מاذا يحمل context.User.Claims إذا فشل
            // Console.WriteLine("Missing Permission: " + requirement.Permission);
        }

        return Task.CompletedTask;
    }
}

// =========================================================================
// 2️⃣ التذكرة (The Requirement): هي القالب الذي يحمل اسم الصلاحية المطلوبة
// =========================================================================
public class PermissionRequirement : IAuthorizationRequirement
{
    // الحقل الذي سيحفظ اسم الصلاحية (مثلاً: "CREATE_PRODUCT")
    public string Permission { get; }

    // مُنشئ الكلاس (Constructor) يستقبل اسم الصلاحية ويحفظها
    // يتم استدعاء هذا المُنشئ أوتوماتيكياً بواسطة الـ PolicyProvider عندما يقرأ جملة [Authorize(Policy="...")]
    public PermissionRequirement(string permission) => Permission = permission;
}

/*
    // context: يحتوي على التوكن المفكوك (بيانات المستخدم الحالي)
    // requirement: يحتوي على التذكرة/الصلاحية المطلوبة للدخول (مثلاً: "CREATE_PRODUCT")
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        // نفتح التوكن (context.User) ونبحث في قائمة الخصائص (Claims) المرفقة به:
        // هل يوجد خاصية نوعها "Permission" (c.Type == "Permission")؟
        // وإذا وجدت، هل قيمتها مطابقة تماماً للكلمة المطلوبة للدخول (c.Value == requirement.Permission)؟
        if (context.User.HasClaim(c => c.Type == "Permission" && c.Value == requirement.Permission))
        {
            // إذا تطابقت، نختم على الطلب باللون الأخضر (Succeed)
            // هذا يُخبر السيرفر: "المستخدم يمتلك الصلاحية، تفضل بفتح الباب للكنترولر".
            context.Succeed(requirement);
        }

        // إرجاع المهمة كمكتملة. 
        // 💡 ملاحظة ذكية: إذا لم يدخل الكود في جملة الـ if السابقة (أي لم يختم بـ Succeed)، 
        // فإن ASP.NET Core يعتبر الطلب "مرفوضاً" تلقائياً، ويرمي للموبايل خطأ 403 Forbidden!
        return Task.CompletedTask;
    }*/