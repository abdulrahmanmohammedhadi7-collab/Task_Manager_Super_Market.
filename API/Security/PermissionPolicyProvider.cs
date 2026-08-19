using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace API.Security;

// هذا الكلاس هو الذي يترجم كلمة [Authorize(Policy="...")] ديناميكياً
public class PermissionPolicyProvider : DefaultAuthorizationPolicyProvider
{
    public PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : base(options) { }

    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        // أولاً نحاول البحث عن الـ Policy في الـ Policies المعرفة مسبقاً
        // مثلاً لو كانت معرفة داخل Program.cs
        var policy = await base.GetPolicyAsync(policyName);

        // إذا لم يجدها
        if (policy == null)
        {
            // نقوم بإنشاء Policy جديدة بشكل ديناميكي
            policy = new AuthorizationPolicyBuilder()

                // نضيف Requirement جديد
                // يحتوي على اسم الصلاحية المطلوبة
                // مثل:
                // CREATE_USER
                // UPDATE_PRODUCT
                // DELETE_CUSTOMER
                .AddRequirements(new PermissionRequirement(policyName))

                // بناء الـ Policy النهائية
                .Build();
        }

        // إرجاع الـ Policy سواء كانت موجودة مسبقاً
        // أو تم إنشاؤها ديناميكياً
        return policy;
    }
}