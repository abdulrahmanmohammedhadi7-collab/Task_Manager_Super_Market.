using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace API.Security;

// هذا الكلاس هو الذي يترجم كلمة [Authorize(Policy="...")] ديناميكياً
public class PermissionPolicyProvider : DefaultAuthorizationPolicyProvider
{
    public PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : base(options) { }

    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        var policy = await base.GetPolicyAsync(policyName);

        if (policy == null)
        {
            policy = new AuthorizationPolicyBuilder()
                .AddRequirements(new PermissionRequirement(policyName)) // يمرر اسم الـ Policy للحارس
                .Build();
        }

        return policy;
    }
}