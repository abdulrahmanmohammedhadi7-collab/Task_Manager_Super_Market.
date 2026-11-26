

namespace Domain.Constants
{

    public static class PermissionCodes
    {
        // تأكد أن النصوص هنا تطابق عمود الكود في جدول الصلاحيات في SQL حرفياً
        public const string ViewAllOrders = "VIEW_ALL_ORDERS";
        public const string ViewInactiveOrders = "VIEW_INACTIVE_ORDERS";
        public const string CreateOrderReturn = "CREATE_ORDER_RETURN";
    }
}
