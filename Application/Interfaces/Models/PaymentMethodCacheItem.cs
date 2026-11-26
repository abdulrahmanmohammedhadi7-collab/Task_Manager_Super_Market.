

namespace Application.Interfaces.Models
{
    // Record خفيف لنقل بيانات طريقة الدفع
    public record PaymentMethodCacheItem(bool? RequiresReference, string MethodName);
}
